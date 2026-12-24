namespace Banco.Canal;

public static class Alcada
{
    public const long OperatorLimitCents = 500_000;
    public const long ManagerLimitCents = 5_000_000;

    public static long LimitCents(string role) => role switch
    {
        "manager" => ManagerLimitCents,
        "operator" => OperatorLimitCents,
        _ => 0,
    };

    public static AuthorizationDecision Decide(string role, string kind, long amountCents)
    {
        if (kind is "card_block" or "statement")
        {
            return new AuthorizationDecision("execute", null);
        }

        if (kind == "account_cancel" && role != "manager")
        {
            return new AuthorizationDecision("needs_approval", "Encerramento de conta exige alçada de gestor.");
        }

        if (amountCents <= LimitCents(role))
        {
            return new AuthorizationDecision("execute", null);
        }

        return new AuthorizationDecision(
            "needs_approval",
            $"Valor acima da alçada de {role}. A proposta fica pendente de um gestor.");
    }
}

public sealed record AuthorizationDecision(string Outcome, string? Reason);
