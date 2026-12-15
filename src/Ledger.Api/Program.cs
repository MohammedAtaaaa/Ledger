using Ledger.Api;
using Ledger.Api.Services;
using Ledger.Api.Storage;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Ledger");

if (string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton<ILedgerStore, InMemoryLedgerStore>();
}
else
{
    builder.Services.AddSingleton<ILedgerStore>(_ => new PostgresLedgerStore(connectionString));
}
builder.Services.AddSingleton<TransferService>();
builder.Services.AddSingleton<DepositService>();

var app = builder.Build();

app.MapPost("/accounts", (CreateAccountRequest request, ILedgerStore store) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
        return Results.BadRequest(new { error = "Name is required." });

    var account = store.AddAccount(request.Name.Trim());
    return Results.Created($"/accounts/{account.Id}", new CreateAccountResponse(account.Id, account.Name));
});

app.MapGet("/accounts/{id:guid}/balance", (Guid id, ILedgerStore store) =>
{
    if (store.FindAccount(id) is null)
        return Results.NotFound(new { error = "Account not found." });

    return Results.Ok(new BalanceResponse(id, store.BalanceOf(id)));
});

app.MapPost("/accounts/{id:guid}/deposit", (Guid id, DepositRequest request, DepositService deposits) =>
{
    var result = deposits.Deposit(id, request.Amount, request.IdempotencyKey);

    if (!result.Succeeded)
    {
        var status = result.Error == TransferError.AccountNotFound
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;

        return Results.Json(new { error = result.Error.ToString() }, statusCode: status);
    }

    var transfer = result.Transfer!;
    return result.WasDuplicate
        ? Results.Ok(new TransferResponse(transfer.Id, transfer.FromAccountId, transfer.ToAccountId,
            transfer.Amount, transfer.CreatedAt, true))
        : Results.Created($"/transfers/{transfer.Id}",
            new TransferResponse(transfer.Id, transfer.FromAccountId, transfer.ToAccountId,
                transfer.Amount, transfer.CreatedAt, false));
});

app.MapPost("/transfers", (CreateTransferRequest request, TransferService transfers) =>
{
    var result = transfers.CreateTransfer(
        request.FromAccountId,
        request.ToAccountId,
        request.Amount,
        request.IdempotencyKey);

    if (!result.Succeeded)
    {
        var status = result.Error == TransferError.AccountNotFound
            ? StatusCodes.Status404NotFound
            : StatusCodes.Status400BadRequest;

        return Results.Json(new { error = result.Error.ToString() }, statusCode: status);
    }

    var transfer = result.Transfer!;
    var body = new TransferResponse(
        transfer.Id,
        transfer.FromAccountId,
        transfer.ToAccountId,
        transfer.Amount,
        transfer.CreatedAt,
        result.WasDuplicate);

    return result.WasDuplicate
        ? Results.Ok(body)
        : Results.Created($"/transfers/{transfer.Id}", body);
});

app.MapGet("/transfers/{id:guid}", (Guid id, ILedgerStore store) =>
{
    var transfer = store.FindTransfer(id);
    if (transfer is null)
        return Results.NotFound(new { error = "Transfer not found." });

    var entries = store.EntriesFor(id)
        .Select(e => new EntryResponse(e.AccountId, e.Amount))
        .ToList();

    return Results.Ok(new
    {
        transfer = new TransferResponse(
            transfer.Id,
            transfer.FromAccountId,
            transfer.ToAccountId,
            transfer.Amount,
            transfer.CreatedAt,
            false),
        entries
    });
});

app.MapGet("/", () => Results.Ok(new
{
    service = "Ledger",
    endpoints = new[]
    {
        "POST /accounts",
        "GET /accounts/{id}/balance",
        "POST /accounts/{id}/deposit",
        "POST /transfers",
        "GET /transfers/{id}"
    }
}));

app.Run();

public partial class Program;
