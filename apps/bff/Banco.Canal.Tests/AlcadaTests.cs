using Banco.Canal;
using Xunit;

namespace Banco.Canal.Tests;

public class AlcadaTests
{
    [Fact]
    public void Operator_can_execute_pix_inside_limit()
    {
        var decision = Alcada.Decide("operator", "pix", 100_000);
        Assert.Equal("execute", decision.Outcome);
    }

    [Fact]
    public void Operator_cannot_execute_pix_above_limit()
    {
        var decision = Alcada.Decide("operator", "pix", Alcada.OperatorLimitCents + 1);
        Assert.Equal("needs_approval", decision.Outcome);
    }

    [Fact]
    public void Account_cancel_requires_manager()
    {
        var decision = Alcada.Decide("operator", "account_cancel", 0);
        Assert.Equal("needs_approval", decision.Outcome);
    }

    [Fact]
    public void Card_block_does_not_depend_on_amount()
    {
        var decision = Alcada.Decide("operator", "card_block", 0);
        Assert.Equal("execute", decision.Outcome);
    }
}
