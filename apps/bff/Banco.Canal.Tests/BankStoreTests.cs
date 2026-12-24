using Banco.Canal;
using Xunit;

namespace Banco.Canal.Tests;

public class BankStoreTests
{
    [Fact]
    public void Same_proposal_cannot_be_executed_twice()
    {
        var store = new BankStore();
        var user = store.Find("maria")!;
        var proposal = store.SaveProposal(
            user.Id,
            new ProposalDraft
            {
                Kind = "pix",
                AmountCents = 10_000,
                PixKey = "destino@example.com",
            });

        var first = store.Authorize(user, proposal, "2580");
        var second = store.Authorize(user, proposal, "2580");

        Assert.True(first.Executed);
        Assert.Equal(409, second.Status);
        Assert.Single(store.Ledger());
    }

    [Fact]
    public void User_cannot_authorize_another_users_proposal()
    {
        var store = new BankStore();
        var owner = store.Find("maria")!;
        var anotherUser = store.Find("joao")!;
        var proposal = store.SaveProposal(
            owner.Id,
            new ProposalDraft { Kind = "card_block", Last4 = "4321" });

        var result = store.Authorize(anotherUser, proposal, "2580");

        Assert.Equal(403, result.Status);
        Assert.False(result.Executed);
    }

    [Fact]
    public void Pix_cannot_overdraw_the_account()
    {
        var store = new BankStore();
        var user = store.Find("maria")!;
        var proposal = store.SaveProposal(
            user.Id,
            new ProposalDraft
            {
                Kind = "pix",
                AmountCents = user.BalanceCents + 1,
                PixKey = "destino@example.com",
            });

        var result = store.Authorize(user, proposal, "2580");

        Assert.Equal(422, result.Status);
        Assert.False(result.Executed);
        Assert.Empty(store.Ledger());
    }
}
