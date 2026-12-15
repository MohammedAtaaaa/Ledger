using Ledger.Api.Domain;
using Npgsql;

namespace Ledger.Api.Storage;

/// <summary>
/// The same ledger, kept in Postgres. The interface does not change: the transfer
/// logic still asks for accounts and entries, it just no longer cares where they live.
/// </summary>
public sealed class PostgresLedgerStore : ILedgerStore
{
    private static readonly Guid TreasuryId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private readonly NpgsqlDataSource _dataSource;
    private readonly Account _treasury;

    public PostgresLedgerStore(string connectionString)
    {
        _dataSource = NpgsqlDataSource.Create(connectionString);
        _treasury = Initialize();
    }

    public Account Treasury => _treasury;

    private Account Initialize()
    {
        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS accounts (
                id uuid PRIMARY KEY,
                name text NOT NULL,
                created_at timestamptz NOT NULL
            );

            CREATE TABLE IF NOT EXISTS transfers (
                id uuid PRIMARY KEY,
                from_account_id uuid NOT NULL REFERENCES accounts (id),
                to_account_id uuid NOT NULL REFERENCES accounts (id),
                amount numeric(19, 4) NOT NULL,
                idempotency_key text NOT NULL UNIQUE,
                created_at timestamptz NOT NULL
            );

            CREATE TABLE IF NOT EXISTS entries (
                id uuid PRIMARY KEY,
                transfer_id uuid NOT NULL REFERENCES transfers (id),
                account_id uuid NOT NULL REFERENCES accounts (id),
                amount numeric(19, 4) NOT NULL,
                created_at timestamptz NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_entries_transfer_id ON entries (transfer_id);
            CREATE INDEX IF NOT EXISTS ix_entries_account_id ON entries (account_id);

            INSERT INTO accounts (id, name, created_at)
            VALUES ('00000000-0000-0000-0000-000000000001', 'Treasury', now())
            ON CONFLICT (id) DO NOTHING;
            """;
        command.ExecuteNonQuery();

        return new Account { Id = TreasuryId, Name = "Treasury" };
    }
    public Account AddAccount(string name)
    {
        var account = new Account { Name = name };

        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "INSERT INTO accounts (id, name, created_at) VALUES (@id, @name, @created_at)";
        command.Parameters.AddWithValue("id", account.Id);
        command.Parameters.AddWithValue("name", account.Name);
        command.Parameters.AddWithValue("created_at", account.CreatedAt);
        command.ExecuteNonQuery();

        return account;
    }

    public Account? FindAccount(Guid id)
    {
        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, created_at FROM accounts WHERE id = @id";
        command.Parameters.AddWithValue("id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadAccount(reader) : null;
    }

    public Transfer? FindTransfer(Guid id)
    {
        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id, from_account_id, to_account_id, amount, idempotency_key, created_at " +
            "FROM transfers WHERE id = @id";
        command.Parameters.AddWithValue("id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTransfer(reader) : null;
    }

    public Transfer? FindTransferByIdempotencyKey(string idempotencyKey)
    {
        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id, from_account_id, to_account_id, amount, idempotency_key, created_at " +
            "FROM transfers WHERE idempotency_key = @key";
        command.Parameters.AddWithValue("key", idempotencyKey);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTransfer(reader) : null;
    }

    public decimal BalanceOf(Guid accountId)
    {
        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COALESCE(SUM(amount), 0) FROM entries WHERE account_id = @id";
        command.Parameters.AddWithValue("id", accountId);

        return (decimal)command.ExecuteScalar()!;
    }

    public IReadOnlyList<Entry> EntriesFor(Guid transferId)
    {
        using var connection = _dataSource.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id, transfer_id, account_id, amount, created_at " +
            "FROM entries WHERE transfer_id = @id ORDER BY created_at, id";
        command.Parameters.AddWithValue("id", transferId);

        var entries = new List<Entry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new Entry
            {
                Id = reader.GetGuid(0),
                TransferId = reader.GetGuid(1),
                AccountId = reader.GetGuid(2),
                Amount = reader.GetDecimal(3),
                CreatedAt = reader.GetFieldValue<DateTimeOffset>(4)
            });
        }

        return entries;
    }
    public void Commit(Transfer transfer, Entry debit, Entry credit)
    {
        if (debit.Amount + credit.Amount != 0m)
            throw new InvalidOperationException("Entries must sum to zero.");

        using var connection = _dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();

        using (var existing = connection.CreateCommand())
        {
            existing.Transaction = transaction;
            existing.CommandText = "SELECT 1 FROM transfers WHERE idempotency_key = @key";
            existing.Parameters.AddWithValue("key", transfer.IdempotencyKey);

            if (existing.ExecuteScalar() is not null)
                throw new InvalidOperationException("A transfer with this idempotency key already exists.");
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText =
                "INSERT INTO transfers (id, from_account_id, to_account_id, amount, idempotency_key, created_at) " +
                "VALUES (@id, @from, @to, @amount, @key, @created_at)";
            insert.Parameters.AddWithValue("id", transfer.Id);
            insert.Parameters.AddWithValue("from", transfer.FromAccountId);
            insert.Parameters.AddWithValue("to", transfer.ToAccountId);
            insert.Parameters.AddWithValue("amount", transfer.Amount);
            insert.Parameters.AddWithValue("key", transfer.IdempotencyKey);
            insert.Parameters.AddWithValue("created_at", transfer.CreatedAt);
            insert.ExecuteNonQuery();
        }

        foreach (var entry in new[] { debit, credit })
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText =
                "INSERT INTO entries (id, transfer_id, account_id, amount, created_at) " +
                "VALUES (@id, @transfer, @account, @amount, @created_at)";
            insert.Parameters.AddWithValue("id", entry.Id);
            insert.Parameters.AddWithValue("transfer", entry.TransferId);
            insert.Parameters.AddWithValue("account", entry.AccountId);
            insert.Parameters.AddWithValue("amount", entry.Amount);
            insert.Parameters.AddWithValue("created_at", entry.CreatedAt);
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
    }
    public CommitResult TryCommitTransfer(Transfer transfer, Entry debit, Entry credit)
    {
        if (debit.Amount + credit.Amount != 0m)
            throw new InvalidOperationException("Entries must sum to zero.");

        using var connection = _dataSource.OpenConnection();
        using var transaction = connection.BeginTransaction();

        foreach (var id in new[] { transfer.FromAccountId, transfer.ToAccountId }.OrderBy(x => x))
        {
            using var lockRow = connection.CreateCommand();
            lockRow.Transaction = transaction;
            lockRow.CommandText = "SELECT 1 FROM accounts WHERE id = @id FOR UPDATE";
            lockRow.Parameters.AddWithValue("id", id);

            if (lockRow.ExecuteScalar() is null)
                throw new InvalidOperationException("Account not found.");
        }

        using (var balanceCommand = connection.CreateCommand())
        {
            balanceCommand.Transaction = transaction;
            balanceCommand.CommandText =
                "SELECT COALESCE(SUM(amount), 0) FROM entries WHERE account_id = @id";
            balanceCommand.Parameters.AddWithValue("id", debit.AccountId);

            var balance = (decimal)balanceCommand.ExecuteScalar()!;
            if (balance + debit.Amount < 0m)
            {
                transaction.Rollback();
                return CommitResult.Insufficient;
            }
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText =
                "INSERT INTO transfers (id, from_account_id, to_account_id, amount, idempotency_key, created_at) " +
                "VALUES (@id, @from, @to, @amount, @key, @created_at)";
            insert.Parameters.AddWithValue("id", transfer.Id);
            insert.Parameters.AddWithValue("from", transfer.FromAccountId);
            insert.Parameters.AddWithValue("to", transfer.ToAccountId);
            insert.Parameters.AddWithValue("amount", transfer.Amount);
            insert.Parameters.AddWithValue("key", transfer.IdempotencyKey);
            insert.Parameters.AddWithValue("created_at", transfer.CreatedAt);
            insert.ExecuteNonQuery();
        }

        foreach (var entry in new[] { debit, credit })
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText =
                "INSERT INTO entries (id, transfer_id, account_id, amount, created_at) " +
                "VALUES (@id, @transfer, @account, @amount, @created_at)";
            insert.Parameters.AddWithValue("id", entry.Id);
            insert.Parameters.AddWithValue("transfer", entry.TransferId);
            insert.Parameters.AddWithValue("account", entry.AccountId);
            insert.Parameters.AddWithValue("amount", entry.Amount);
            insert.Parameters.AddWithValue("created_at", entry.CreatedAt);
            insert.ExecuteNonQuery();
        }

        transaction.Commit();
        return CommitResult.Ok;
    }

    private static Account ReadAccount(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0),
        Name = reader.GetString(1),
        CreatedAt = reader.GetFieldValue<DateTimeOffset>(2)
    };

    private static Transfer ReadTransfer(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0),
        FromAccountId = reader.GetGuid(1),
        ToAccountId = reader.GetGuid(2),
        Amount = reader.GetDecimal(3),
        IdempotencyKey = reader.GetString(4),
        CreatedAt = reader.GetFieldValue<DateTimeOffset>(5)
    };
}
