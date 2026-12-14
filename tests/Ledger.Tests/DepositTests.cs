using Ledger.Api.Services;
using Xunit;

namespace Ledger.Tests;

public class DepositTests
{
    [Fact]
    public void A_deposit_credits_the_account_and_debits_the_treasury()
    {
        var store = new Ledger.Api.Storage.InMemoryLedgerStore();
        var deposits = new DepositService(store);
        var account = store.AddAccount("wallet");

        var result = deposits.Deposit(account.Id, 250m, "dep-1");

        Assert.True(result.Succeeded);
        Assert.Equal(250m, store.BalanceOf(account.Id));
        Assert.Equal(-250m, store.BalanceOf(store.Treasury.Id));
    }

    [Fact]
    public void A_repeated_deposit_key_credits_once()
    {
        var store = new Ledger.Api.Storage.InMemoryLedgerStore();
        var deposits = new DepositService(store);
        var account = store.AddAccount("wallet");

        deposits.Deposit(account.Id, 100m, "dep-1");
        var second = deposits.Deposit(account.Id, 100m, "dep-1");

        Assert.True(second.WasDuplicate);
        Assert.Equal(100m, store.BalanceOf(account.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_deposit_that_is_not_positive_is_refused(decimal amount)
    {
        var store = new Ledger.Api.Storage.InMemoryLedgerStore();
        var deposits = new DepositService(store);
        var account = store.AddAccount("wallet");

        var result = deposits.Deposit(account.Id, amount, "dep-bad");

        Assert.False(result.Succeeded);
        Assert.Equal(0m, store.BalanceOf(account.Id));
    }

    [Fact]
    public void Deposits_plus_transfers_leave_the_whole_ledger_at_zero()
    {
        var store = new Ledger.Api.Storage.InMemoryLedgerStore();
        var deposits = new DepositService(store);
        var transfers = new TransferService(store);

        var account = store.AddAccount("wallet");
        var other = store.AddAccount("shop");

        deposits.Deposit(account.Id, 500m, "dep-1");
        deposits.Deposit(other.Id, 200m, "dep-2");
        transfers.CreateTransfer(account.Id, other.Id, 120m, "tr-1");

        var total = store.BalanceOf(store.Treasury.Id)
                    + store.BalanceOf(account.Id)
                    + store.BalanceOf(other.Id);

        Assert.Equal(0m, total);
        Assert.Equal(380m, store.BalanceOf(account.Id));
        Assert.Equal(320m, store.BalanceOf(other.Id));
    }
}
