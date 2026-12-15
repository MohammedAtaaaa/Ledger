using Ledger.Api.Domain;

namespace Ledger.Api.Storage;

public sealed class InMemoryLedgerStore : ILedgerStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Account> _accounts = new();
    private readonly Dictionary<Guid, Transfer> _transfers = new();
    private readonly Dictionary<string, Guid> _transfersByKey = new(StringComparer.Ordinal);
    private readonly List<Entry> _entries = new();

    public InMemoryLedgerStore()
    {
        Treasury = new Account { Name = "treasury" };
        _accounts[Treasury.Id] = Treasury;
    }

    public Account Treasury { get; }

    public Account AddAccount(string name)
    {
        var account = new Account { Name = name };
        lock (_gate) _accounts[account.Id] = account;
        return account;
    }

    public Account? FindAccount(Guid id)
    {
        lock (_gate) return _accounts.GetValueOrDefault(id);
    }

    public Transfer? FindTransferByIdempotencyKey(string idempotencyKey)
    {
        lock (_gate)
        {
            return _transfersByKey.TryGetValue(idempotencyKey, out var id)
                ? _transfers.GetValueOrDefault(id)
                : null;
        }
    }

    public Transfer? FindTransfer(Guid id)
    {
        lock (_gate) return _transfers.GetValueOrDefault(id);
    }

    public decimal BalanceOf(Guid accountId)
    {
        lock (_gate) return _entries.Where(e => e.AccountId == accountId).Sum(e => e.Amount);
    }

    public IReadOnlyList<Entry> EntriesFor(Guid transferId)
    {
        lock (_gate) return _entries.Where(e => e.TransferId == transferId).ToList();
    }

    public void Commit(Transfer transfer, Entry debit, Entry credit)
    {
        lock (_gate)
        {
            if (debit.Amount + credit.Amount != 0m)
                throw new InvalidOperationException("Entries must sum to zero.");

            if (_transfersByKey.ContainsKey(transfer.IdempotencyKey))
                throw new InvalidOperationException("A transfer with this idempotency key already exists.");

            _transfers[transfer.Id] = transfer;
            _transfersByKey[transfer.IdempotencyKey] = transfer.Id;
            _entries.Add(debit);
            _entries.Add(credit);
        }
    }

    public CommitResult TryCommitTransfer(Transfer transfer, Entry debit, Entry credit)
    {
        lock (_gate)
        {
            var balance = _entries.Where(e => e.AccountId == debit.AccountId).Sum(e => e.Amount);

            if (balance + debit.Amount < 0m)
                return CommitResult.Insufficient;

            Commit(transfer, debit, credit);
            return CommitResult.Ok;
        }
    }
}
