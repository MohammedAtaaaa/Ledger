using Ledger.Api.Services;
using Xunit;

namespace Ledger.Tests;

public class IdempotencyTests
{
    [Fact]
    public void Sending_the_same_key_twice_moves_the_money_once()
    {
        var (store, transfers, from, to) = TestStore.Funded();

        var first = transfers.CreateTransfer(from, to, 40m, "same-key");
        var second = transfers.CreateTransfer(from, to, 40m, "same-key");

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.False(first.WasDuplicate);
        Assert.True(second.WasDuplicate);
        Assert.Equal(first.Transfer!.Id, second.Transfer!.Id);

        Assert.Equal(60m, store.BalanceOf(from));
        Assert.Equal(40m, store.BalanceOf(to));
        Assert.Single(store.EntriesFor(first.Transfer.Id), e => e.Amount == 40m);
    }

    [Fact]
    public void A_retry_after_the_balance_would_now_fail_still_returns_the_original()
    {
        var (store, transfers, from, to) = TestStore.Funded();

        var first = transfers.CreateTransfer(from, to, 100m, "all-of-it");
        var retry = transfers.CreateTransfer(from, to, 100m, "all-of-it");

        Assert.True(retry.Succeeded);
        Assert.True(retry.WasDuplicate);
        Assert.Equal(0m, store.BalanceOf(from));
        Assert.Equal(100m, store.BalanceOf(to));
        Assert.Equal(first.Transfer!.Id, retry.Transfer!.Id);
    }

    [Fact]
    public void An_empty_idempotency_key_is_refused()
    {
        var (_, transfers, from, to) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, to, 10m, "   ");

        Assert.False(result.Succeeded);
        Assert.Equal(TransferError.InvalidAmount, result.Error);
    }
}
