using Ledger.Api.Domain;
using Ledger.Api.Services;
using Ledger.Api.Storage;

namespace Ledger.Tests;

public static class TestStore
{
    public static (InMemoryLedgerStore Store, TransferService Transfers, Guid From, Guid To) Funded(
        decimal openingBalance = 100m)
    {
        var store = new InMemoryLedgerStore();
        var from = store.AddAccount("wallet");
        var to = store.AddAccount("shop");

        if (openingBalance > 0)
        {
            var seed = new Transfer
            {
                FromAccountId = store.Treasury.Id,
                ToAccountId = from.Id,
                Amount = openingBalance,
                IdempotencyKey = "seed"
            };

            store.Commit(
                seed,
                new Entry { TransferId = seed.Id, AccountId = store.Treasury.Id, Amount = -openingBalance },
                new Entry { TransferId = seed.Id, AccountId = from.Id, Amount = openingBalance });
        }

        return (store, new TransferService(store), from.Id, to.Id);
    }
}
