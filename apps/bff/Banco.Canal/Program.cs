using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Banco.Canal;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var jwtKey = Environment.GetEnvironmentVariable("JWT_KEY")
    ?? builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Configure Jwt:Key com pelo menos 32 caracteres.");
if (jwtKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key deve ter pelo menos 32 caracteres.");
}
var agentUrl = Environment.GetEnvironmentVariable("AGENT_URL")
    ?? builder.Configuration["Agent:Url"]
    ?? "http://localhost:8000";
var internalKey = Environment.GetEnvironmentVariable("INTERNAL_KEY")
    ?? builder.Configuration["Internal:Key"]
    ?? throw new InvalidOperationException("Configure Internal:Key.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "canal-atendimento";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "canal-atendimento-clients";
var corsOrigins = Environment.GetEnvironmentVariable("CORS_ORIGINS")?.Split(
    ',',
    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
    ?? ["http://localhost:5173"];
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
var telemetry = new ActivitySource("Banco.Canal");

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 64 * 1024);
builder.Services.AddSingleton<BankStore>();
builder.Services.AddHttpClient("agent", client =>
{
    client.BaseAddress = new Uri(agentUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault()
        ?? Activity.Current?.TraceId.ToString()
        ?? Guid.NewGuid().ToString("N");
    context.Response.Headers["X-Correlation-ID"] = correlationId;
    using (app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
    {
        await next();
    }
});
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { ok = true, service = "bff" }));

app.MapGet("/internal/snapshot", (HttpRequest request, BankStore store) =>
{
    if (!FixedTimeEquals(internalKey, request.Headers["X-Internal-Key"].ToString()))
    {
        return Results.Unauthorized();
    }

    return Results.Ok(store.Snapshot());
});

app.MapPost("/auth/login", (LoginRequest body, BankStore store) =>
{
    var user = store.Find(body.Username);
    if (user is null || user.Password != body.Password)
    {
        return Results.Unauthorized();
    }

    var token = new JwtSecurityToken(
        claims:
        [
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role),
        ],
        expires: DateTime.UtcNow.AddHours(8),
        issuer: jwtIssuer,
        audience: jwtAudience,
        signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new
    {
        accessToken = new JwtSecurityTokenHandler().WriteToken(token),
        user = new { user.Id, user.Name, user.Role, alcadaLimitCents = Alcada.LimitCents(user.Role) },
    });
}).RequireRateLimiting("api");

app.MapGet("/me", (ClaimsPrincipal principal, BankStore store) =>
{
    var user = RequireUser(principal, store);
    return Results.Ok(store.CustomerView(user));
}).RequireAuthorization().RequireRateLimiting("api");

app.MapPost("/chat", async (
    ChatRequest body,
    ClaimsPrincipal principal,
    BankStore store,
    IHttpClientFactory httpFactory,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(body.Message) || body.Message.Length > 4_000)
    {
        return Results.BadRequest(new { error = "A mensagem deve ter entre 1 e 4000 caracteres." });
    }

    var user = RequireUser(principal, store);
    var client = httpFactory.CreateClient("agent");
    using var response = await client.PostAsJsonAsync(
        "/turn",
        new { message = body.Message, customer = store.CustomerView(user) },
        cancellationToken);
    response.EnsureSuccessStatusCode();
    var turn = await response.Content.ReadFromJsonAsync<AgentTurn>(cancellationToken: cancellationToken)
        ?? throw new InvalidOperationException("O agente devolveu uma resposta vazia.");
    return Results.Ok(WithStoredProposal(store, user, turn));
}).RequireAuthorization().RequireRateLimiting("api");

app.MapPost("/chat/stream", async (
    HttpContext context,
    ChatRequest body,
    ClaimsPrincipal principal,
    BankStore store,
    IHttpClientFactory httpFactory,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(body.Message) || body.Message.Length > 4_000)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    var user = RequireUser(principal, store);
    var client = httpFactory.CreateClient("agent");
    using var response = await client.PostAsJsonAsync(
        "/turn/stream",
        new { message = body.Message, customer = store.CustomerView(user) },
        cancellationToken);
    response.EnsureSuccessStatusCode();
    context.Response.Headers.ContentType = "text/event-stream";
    using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellationToken));
    string? eventName = null;
    while (await reader.ReadLineAsync(cancellationToken) is { } line)
    {
        if (line.StartsWith("event:"))
        {
            eventName = line["event:".Length..].Trim();
        }
        else if (line.StartsWith("data:") && eventName == "meta")
        {
            var json = line["data:".Length..].Trim();
            var turn = JsonSerializer.Deserialize<AgentTurn>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new AgentTurn();
            var stored = WithStoredProposal(store, user, turn);
            await context.Response.WriteAsync(
                $"event: meta\ndata: {JsonSerializer.Serialize(stored)}\n\n",
                cancellationToken);
            await context.Response.Body.FlushAsync(cancellationToken);
        }
        else if (line.Length == 0)
        {
            eventName = null;
        }
        else
        {
            await context.Response.WriteAsync(line + "\n", cancellationToken);
            if (line.StartsWith("data:"))
            {
                await context.Response.WriteAsync("\n", cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
            }
        }
    }
}).RequireAuthorization().RequireRateLimiting("api");

app.MapPost("/proposals/{id}/authorize", (string id, AuthorizeRequest body, ClaimsPrincipal principal, BankStore store) =>
{
    using var activity = telemetry.StartActivity("proposal.authorize");
    var user = RequireUser(principal, store);
    var proposal = store.FindProposal(id);
    if (proposal is null)
    {
        return Results.NotFound();
    }

    var result = store.Authorize(user, proposal, body.TransactionalPassword);
    if (result.Error is not null)
    {
        return Results.Json(new { error = result.Error }, statusCode: result.Status);
    }

    if (result.Executed)
    {
        PublishExecution(result.Proposal!);
    }

    return Results.Ok(new { result.Proposal, result.Executed, balanceCents = user.BalanceCents });
}).RequireAuthorization().RequireRateLimiting("api");

app.MapGet("/ledger", (BankStore store) => store.Ledger()).RequireAuthorization();

app.Run();

static void PublishExecution(StoredProposal proposal)
{
    var url = Environment.GetEnvironmentVariable("RABBITMQ_URL");
    if (string.IsNullOrWhiteSpace(url))
    {
        return;
    }

    try
    {
        var factory = new RabbitMQ.Client.ConnectionFactory { Uri = new Uri(url) };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        channel.QueueDeclare("operations.authorized", durable: true, exclusive: false, autoDelete: false, arguments: null);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { proposal.Id, proposal.Kind, proposal.AmountCents }));
        channel.BasicPublish("", "operations.authorized", mandatory: false, basicProperties: null, body: body);
    }
    catch
    {
        // A fila é o caminho de produção. Sem broker, o core em memória já executou.
    }
}

static UserAccount RequireUser(ClaimsPrincipal principal, BankStore store)
{
    var id = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Token sem usuário.");
    return store.Find(id) ?? throw new InvalidOperationException("Usuário não encontrado.");
}

static bool FixedTimeEquals(string expected, string provided)
{
    var left = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
    var right = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
    return CryptographicOperations.FixedTimeEquals(left, right);
}

static object WithStoredProposal(BankStore store, UserAccount user, AgentTurn turn)
{
    if (turn.Proposal is not null && !IsValidProposal(turn.Proposal))
    {
        return new
        {
            reply = "O agente produziu uma proposta inválida. Nenhuma operação foi criada.",
            turn.Intent,
            turn.Confidence,
            turn.Citations,
            proposal = (object?)null,
        };
    }

    StoredProposal? stored = turn.Proposal is null ? null : store.SaveProposal(user.Id, turn.Proposal);
    return new
    {
        turn.Reply,
        turn.Intent,
        turn.Confidence,
        turn.Citations,
        proposal = stored is null ? null : new
        {
            stored.Id,
            stored.Kind,
            stored.AmountCents,
            stored.Status,
            stored.Draft,
        },
    };
}

static bool IsValidProposal(ProposalDraft proposal)
{
    string[] allowedKinds = ["pix", "boleto_batch", "open_finance", "card_block", "account_cancel"];
    if (!allowedKinds.Contains(proposal.Kind, StringComparer.Ordinal) || proposal.AmountCents < 0)
    {
        return false;
    }

    return proposal.Kind != "pix"
        || (!string.IsNullOrWhiteSpace(proposal.PixKey) && proposal.AmountCents > 0);
}
