# Ledger

A money transfer service in .NET where the balance cannot go missing.

Two accounts, a transfer between them, and a set of rules that make it impossible for money to appear or disappear. The interesting part is not the happy path, it is what happens when the same request arrives twice or the sender does not have the funds.

## The rules

- **Every transfer writes two entries that sum to zero.** The sender goes negative by exactly what the receiver gains. Balances are never stored, they are summed from the entries, so a balance cannot drift away from its history.
- **A retry is not a second transfer.** Every request carries an idempotency key. The same key returns the original transfer with `duplicate: true` and writes nothing.
- **The idempotency check runs before every other rule.** A client retrying a request it already sent gets its original answer back, even if the balance would now be too low to repeat it.
- **Refusals change nothing.** Insufficient funds, transferring to yourself, an unknown account or a non-positive amount all return before a single row is written.

## Endpoints

| method | path | what it does |
| --- | --- | --- |
| POST | `/accounts` | create an account |
| GET | `/accounts/{id}/balance` | current balance, summed from entries |
| POST | `/accounts/{id}/deposit` | issue money from the treasury account |
| POST | `/transfers` | move money between two accounts |
| GET | `/transfers/{id}` | a transfer and its two entries |

A deposit is written as a transfer from a treasury account, so the whole ledger still sums to zero after every operation.

## Run it

```
dotnet run --project src/Ledger.Api
```

The service starts on the port ASP.NET picks. `GET /` lists the endpoints.

## Test it

```
dotnet test
```

16 tests covering the invariants above, including that 50 transfers in a row leave the total across both accounts unchanged.

## Storage

The service runs on either store behind `ILedgerStore`: an in-memory one for tests, and Postgres when a `Ledger` connection string is configured.

```
ConnectionStrings__Ledger="Host=localhost;Port=5432;Username=postgres;Password=...;Database=ledger" dotnet run --project src/Ledger.Api
```

The Postgres store locks the two account rows with `SELECT ... FOR UPDATE`, in a fixed order, before it reads the balance, so the check and the write are one step. Two concurrent transfers cannot both pass the check, and taking the locks in the same order every time means two transfers between the same accounts cannot deadlock.

## What is next

- Run the test suite against Postgres in CI, not only against the in-memory store.
- Remove the duplicated write path in the Postgres store: `Commit` and `TryCommitTransfer` insert the same rows.
