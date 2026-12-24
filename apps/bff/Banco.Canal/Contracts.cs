namespace Banco.Canal;

public sealed record LoginRequest(string Username, string Password);
public sealed record ChatRequest(string Message);
public sealed record AuthorizeRequest(string TransactionalPassword);

public sealed record Citation(string Id, string Title, double Score);

public sealed class ProposalDraft
{
    public string Kind { get; set; } = "";
    public long AmountCents { get; set; }
    public string? PixKey { get; set; }
    public string? RecipientName { get; set; }
    public int? FeeCents { get; set; }
    public string? Last4 { get; set; }
    public string? Source { get; set; }
    public int? Count { get; set; }
    public string? Institution { get; set; }
    public string? Consent { get; set; }
    public List<string>? Checklist { get; set; }
    public string? Summary { get; set; }
}

public sealed class AgentTurn
{
    public string Reply { get; set; } = "";
    public string Intent { get; set; } = "unknown";
    public double Confidence { get; set; }
    public List<Citation> Citations { get; set; } = [];
    public ProposalDraft? Proposal { get; set; }
}

public sealed class StoredProposal
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string Kind { get; init; }
    public long AmountCents { get; init; }
    public string Status { get; set; } = "pending";
    public string? Reason { get; set; }
    public ProposalDraft Draft { get; init; } = new();
}
