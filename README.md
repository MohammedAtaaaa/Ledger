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

## What is next

- Swap the in-memory store for Postgres behind the same `ILedgerStore` interface, with the transfer and its two entries written in one transaction.
- Row locks on the account being debited, so two concurrent transfers cannot both read the same balance.
- A concurrency test that fires a hundred transfers at once and checks the total is still zero.
