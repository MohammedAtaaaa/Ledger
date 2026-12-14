namespace Ledger.Api.Domain;

public sealed class Transfer
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid FromAccountId { get; init; }
    public Guid ToAccountId { get; init; }
    public decimal Amount { get; init; }
    public string IdempotencyKey { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
