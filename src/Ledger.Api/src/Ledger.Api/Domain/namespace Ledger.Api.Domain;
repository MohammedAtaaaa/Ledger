namespace Ledger.Api.Domain;

public sealed class Entry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid TransferId { get; init; }
    public Guid AccountId { get; init; }
    public decimal Amount { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
