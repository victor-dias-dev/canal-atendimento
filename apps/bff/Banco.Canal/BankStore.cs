using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Banco.Canal;

public sealed class BankStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, UserAccount> _users;
    private readonly Dictionary<string, StoredProposal> _proposals = new();
    private readonly List<LedgerEntry> _ledger = [];
    private readonly JsonElement _snapshot;

    public BankStore()
    {
        var path = FindSnapshot();
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        _snapshot = document.RootElement.Clone();
        var balance = _snapshot.GetProperty("balanceCents").GetInt64();
        _users = new Dictionary<string, UserAccount>(StringComparer.OrdinalIgnoreCase)
        {
            ["maria"] = new UserAccount("maria", "Maria Alves", "manager", "demo", "2580", balance),
            ["joao"] = new UserAccount("joao", "João Pereira", "operator", "demo", "2580", balance),
        };
    }

    public UserAccount? Find(string username)
    {
        lock (_gate)
        {
            return _users.TryGetValue(username, out var user) ? user : null;
        }
    }

    public JsonElement Snapshot()
    {
        lock (_gate)
        {
            return _snapshot;
        }
    }

    public object CustomerView(UserAccount user)
    {
        lock (_gate)
        {
            return new
            {
                userId = user.Id,
                name = user.Name,
                role = user.Role,
                company = _snapshot.GetProperty("company").GetString(),
                balanceCents = user.BalanceCents,
                cards = _snapshot.GetProperty("cards"),
                alcadaLimitCents = Alcada.LimitCents(user.Role),
            };
        }
    }

    public StoredProposal SaveProposal(string userId, ProposalDraft draft)
    {
        var stored = new StoredProposal
        {
            Id = Guid.NewGuid().ToString("N"),
            UserId = userId,
            Kind = draft.Kind,
            AmountCents = draft.AmountCents,
            Draft = draft,
        };
        lock (_gate)
        {
            _proposals[stored.Id] = stored;
        }
        return stored;
    }

    public StoredProposal? FindProposal(string id)
    {
        lock (_gate)
        {
            return _proposals.TryGetValue(id, out var proposal) ? proposal : null;
        }
    }

    public AuthorizeResult Authorize(UserAccount user, StoredProposal proposal, string password)
    {
        lock (_gate)
        {
            if (!string.Equals(proposal.UserId, user.Id, StringComparison.Ordinal))
            {
                return AuthorizeResult.Fail(403, "Proposta de outro usuário.");
            }

            if (proposal.Status is not "pending")
            {
                return AuthorizeResult.Fail(409, "Proposta já decidida.");
            }

            if (!FixedTimeEquals(user.TransactionalPassword, password))
            {
                return AuthorizeResult.Fail(401, "Senha transacional inválida.");
            }

            var totalDebit = proposal.AmountCents + (proposal.Draft.FeeCents ?? 0);
            if (proposal.Kind is "pix" or "open_finance" && totalDebit > user.BalanceCents)
            {
                return AuthorizeResult.Fail(422, "Saldo insuficiente.");
            }

            var decision = Alcada.Decide(user.Role, proposal.Kind, proposal.AmountCents);
            if (decision.Outcome == "needs_approval")
            {
                proposal.Status = "needs_approval";
                proposal.Reason = decision.Reason;
                return AuthorizeResult.Ok(proposal, executed: false);
            }

            Execute(user, proposal);
            proposal.Status = "executed";
            return AuthorizeResult.Ok(proposal, executed: true);
        }
    }

    public IReadOnlyList<LedgerEntry> Ledger()
    {
        lock (_gate)
        {
            return _ledger.ToArray();
        }
    }

    private void Execute(UserAccount user, StoredProposal proposal)
    {
        var entry = new LedgerEntry(Guid.NewGuid().ToString("N"), proposal.Kind, proposal.AmountCents, proposal.Id);
        _ledger.Add(entry);
        if (proposal.Kind is "pix" or "open_finance")
        {
            user.BalanceCents -= proposal.AmountCents + (proposal.Draft.FeeCents ?? 0);
        }
    }

    private static bool FixedTimeEquals(string expected, string provided)
    {
        var left = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var right = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(left, right);
    }

    private static string FindSnapshot()
    {
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "data", "core_snapshot.json"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "core_snapshot.json")),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "data", "core_snapshot.json")),
        };
        return candidates.First(File.Exists);
    }
}

public sealed class UserAccount
{
    public UserAccount(string id, string name, string role, string password, string transactionalPassword, long balanceCents)
    {
        Id = id;
        Name = name;
        Role = role;
        Password = password;
        TransactionalPassword = transactionalPassword;
        BalanceCents = balanceCents;
    }

    public string Id { get; }
    public string Name { get; }
    public string Role { get; }
    public string Password { get; }
    public string TransactionalPassword { get; }
    public long BalanceCents { get; set; }
}

public sealed record LedgerEntry(string Id, string Kind, long AmountCents, string ProposalId);

public sealed record AuthorizeResult(int Status, string? Error, StoredProposal? Proposal, bool Executed)
{
    public static AuthorizeResult Fail(int status, string error) => new(status, error, null, false);
    public static AuthorizeResult Ok(StoredProposal proposal, bool executed) => new(200, null, proposal, executed);
}
