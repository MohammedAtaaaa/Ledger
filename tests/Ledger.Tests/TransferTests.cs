using Ledger.Api.Services;
using Xunit;

namespace Ledger.Tests;

public class TransferTests
{
    [Fact]
    public void A_transfer_moves_the_money_and_nothing_is_created_or_destroyed()
    {
        var (store, transfers, from, to) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, to, 30m, "key-1");

        Assert.True(result.Succeeded);
        Assert.Equal(70m, store.BalanceOf(from));
        Assert.Equal(30m, store.BalanceOf(to));
    }

    [Fact]
    public void Every_transfer_writes_two_entries_that_sum_to_zero()
    {
        var (store, transfers, from, to) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, to, 25.50m, "key-1");

        var entries = store.EntriesFor(result.Transfer!.Id);
        Assert.Equal(2, entries.Count);
        Assert.Equal(0m, entries.Sum(e => e.Amount));
        Assert.Contains(entries, e => e.AccountId == from && e.Amount == -25.50m);
        Assert.Contains(entries, e => e.AccountId == to && e.Amount == 25.50m);
    }

    [Fact]
    public void A_transfer_larger_than_the_balance_is_refused_and_changes_nothing()
    {
        var (store, transfers, from, to) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, to, 100.01m, "too-much");

        Assert.False(result.Succeeded);
        Assert.Equal(TransferError.InsufficientFunds, result.Error);
        Assert.Equal(100m, store.BalanceOf(from));
        Assert.Equal(0m, store.BalanceOf(to));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void An_amount_that_is_not_positive_is_refused(decimal amount)
    {
        var (store, transfers, from, to) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, to, amount, "bad-amount");

        Assert.False(result.Succeeded);
        Assert.Equal(TransferError.InvalidAmount, result.Error);
        Assert.Equal(100m, store.BalanceOf(from));
    }

    [Fact]
    public void Transferring_to_the_same_account_is_refused()
    {
        var (store, transfers, from, _) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, from, 10m, "self");

        Assert.False(result.Succeeded);
        Assert.Equal(TransferError.SameAccount, result.Error);
        Assert.Equal(100m, store.BalanceOf(from));
    }

    [Fact]
    public void An_unknown_account_is_refused()
    {
        var (store, transfers, from, _) = TestStore.Funded();

        var result = transfers.CreateTransfer(from, Guid.NewGuid(), 10m, "ghost");

        Assert.False(result.Succeeded);
        Assert.Equal(TransferError.AccountNotFound, result.Error);
        Assert.Equal(100m, store.BalanceOf(from));
    }

    [Fact]
    public void Many_transfers_in_a_row_keep_the_total_constant()
    {
        var (store, transfers, from, to) = TestStore.Funded(1000m);

        for (var i = 0; i < 50; i++)
            Assert.True(transfers.CreateTransfer(from, to, 7m, $"key-{i}").Succeeded);

        Assert.Equal(1000m - 350m, store.BalanceOf(from));
        Assert.Equal(350m, store.BalanceOf(to));
        Assert.Equal(1000m, store.BalanceOf(from) + store.BalanceOf(to));
    }
}
