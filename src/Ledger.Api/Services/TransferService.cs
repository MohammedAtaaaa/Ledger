using Ledger.Api.Domain;
using Ledger.Api.Storage;

namespace Ledger.Api.Services;

public sealed class TransferService
{
    private readonly ILedgerStore _store;

    public TransferService(ILedgerStore store) => _store = store;

    public TransferResult CreateTransfer(
        Guid fromAccountId,
        Guid toAccountId,
        decimal amount,
        string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return TransferResult.Fail(TransferError.InvalidAmount);

        var existing = _store.FindTransferByIdempotencyKey(idempotencyKey);
        if (existing is not null)
            return TransferResult.Ok(existing, duplicate: true);

        if (amount <= 0m)
            return TransferResult.Fail(TransferError.InvalidAmount);

        if (fromAccountId == toAccountId)
            return TransferResult.Fail(TransferError.SameAccount);

        if (_store.FindAccount(fromAccountId) is null || _store.FindAccount(toAccountId) is null)
            return TransferResult.Fail(TransferError.AccountNotFound);

        if (_store.BalanceOf(fromAccountId) < amount)
            return TransferResult.Fail(TransferError.InsufficientFunds);

        var transfer = new Transfer
        {
            FromAccountId = fromAccountId,
            ToAccountId = toAccountId,
            Amount = amount,
            IdempotencyKey = idempotencyKey
        };

        var debit = new Entry
        {
            TransferId = transfer.Id,
            AccountId = fromAccountId,
            Amount = -amount
        };

        var credit = new Entry
        {
            TransferId = transfer.Id,
            AccountId = toAccountId,
            Amount = amount
        };

        _store.Commit(transfer, debit, credit);

        return TransferResult.Ok(transfer, duplicate: false);
    }
}
