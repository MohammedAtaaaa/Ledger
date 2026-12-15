using Ledger.Api.Domain;

namespace Ledger.Api.Storage;

public enum CommitOutcome
{
    Committed,
    InsufficientFunds
}

public readonly record struct CommitResult(CommitOutcome Outcome)
{
    public bool Committed => Outcome == CommitOutcome.Committed;

    public static CommitResult Ok => new(CommitOutcome.Committed);

    public static CommitResult Insufficient => new(CommitOutcome.InsufficientFunds);
}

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
    CommitResult TryCommitTransfer(Transfer transfer, Entry debit, Entry credit);
}
