using Ledger.Api.Domain;
using Ledger.Api.Storage;

namespace Ledger.Api.Services;

public sealed class DepositService
{
    private readonly ILedgerStore _store;

    public DepositService(ILedgerStore store) => _store = store;

    public TransferResult Deposit(Guid accountId, decimal amount, string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return TransferResult.Fail(TransferError.InvalidAmount);

        var existing = _store.FindTransferByIdempotencyKey(idempotencyKey);
        if (existing is not null)
            return TransferResult.Ok(existing, duplicate: true);

        if (amount <= 0m)
            return TransferResult.Fail(TransferError.InvalidAmount);

        if (_store.FindAccount(accountId) is null)
            return TransferResult.Fail(TransferError.AccountNotFound);

        var transfer = new Transfer
        {
            FromAccountId = _store.Treasury.Id,
            ToAccountId = accountId,
            Amount = amount,
            IdempotencyKey = idempotencyKey
        };

        var debit = new Entry
        {
            TransferId = transfer.Id,
            AccountId = _store.Treasury.Id,
            Amount = -amount
        };

        var credit = new Entry
        {
            TransferId = transfer.Id,
            AccountId = accountId,
            Amount = amount
        };

        _store.Commit(transfer, debit, credit);

        return TransferResult.Ok(transfer, duplicate: false);
    }
}
