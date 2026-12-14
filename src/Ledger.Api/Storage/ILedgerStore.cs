src/Ledger.Api/Storage/ILedgerStore.cs

using Ledger.Api.Domain;

namespace Ledger.Api.Storage;

public interface ILedgerStore
{
    Account Treasury { get; }
    Account AddAccount(string name);
    Account? FindAccount(Guid id);
    Transfer? FindTransferByIdempotencyKey(string idempotencyKey);
    Transfer? FindTransfer(Guid id);
    decimal BalanceOf(Guid accountId);
    IReadOnlyList<Entry> EntriesFor(Guid transferId);
    void Commit(Transfer transfer, Entry debit, Entry credit);
}
