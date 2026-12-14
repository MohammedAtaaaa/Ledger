namespace Ledger.Api;

public sealed record CreateAccountRequest(string Name);

public sealed record CreateAccountResponse(Guid Id, string Name);

public sealed record DepositRequest(decimal Amount, string IdempotencyKey);

public sealed record CreateTransferRequest(
    Guid FromAccountId,
    Guid ToAccountId,
    decimal Amount,
    string IdempotencyKey);

public sealed record TransferResponse(
    Guid Id,
    Guid FromAccountId,
    Guid ToAccountId,
    decimal Amount,
    DateTimeOffset CreatedAt,
    bool Duplicate);

public sealed record BalanceResponse(Guid AccountId, decimal Balance);

public sealed record EntryResponse(Guid AccountId, decimal Amount);
