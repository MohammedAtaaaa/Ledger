١. src/Ledger.Api/Services/TransferResult.cs

using Ledger.Api.Domain;

namespace Ledger.Api.Services;

public enum TransferError
{
    None,
    InvalidAmount,
    SameAccount,
    AccountNotFound,
    InsufficientFunds
}

public sealed record TransferResult(
    bool Succeeded,
    TransferError Error,
    Transfer? Transfer,
    bool WasDuplicate)
{
    public static TransferResult Ok(Transfer transfer, bool duplicate) =>
        new(true, TransferError.None, transfer, duplicate);

    public static TransferResult Fail(TransferError error) =>
        new(false, error, null, false);
}
