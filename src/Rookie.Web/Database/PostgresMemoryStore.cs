using Npgsql;
using Rookie.Web.Memories;

namespace Rookie.Web.Database;

/// <summary>Keeps memories in PostgreSQL. The tables are described in schema.sql.</summary>
public sealed class PostgresMemoryStore(NpgsqlDataSource database) : IMemoryStore
{
    private const string EnabledSetting = "memory_enabled";

    public Task<IReadOnlyList<Memory>> ListAsync() => RunAsync<IReadOnlyList<Memory>>(async () =>
    {
        await using var command = database.CreateCommand(
            "SELECT id, content, private, created_at, source_message_id FROM rookie_memories ORDER BY created_at, id");
        await using var row = await command.ExecuteReaderAsync();

        var memories = new List<Memory>();
        while (await row.ReadAsync())
        {
            memories.Add(new Memory(
                row.GetGuid(0),
                row.GetString(1),
                row.GetBoolean(2),
                row.GetFieldValue<DateTimeOffset>(3),
                row.IsDBNull(4) ? null : row.GetGuid(4)));
        }

        return memories;
    });

    // The source message is looked up: if it was never saved, the memory is kept without it.
    public Task SaveAsync(Memory memory) => ExecuteAsync(
        """
        INSERT INTO rookie_memories (id, content, private, created_at, source_message_id)
        VALUES ($1, $2, $3, $4, (SELECT id FROM rookie_chat_messages WHERE id = $5))
        ON CONFLICT (id) DO UPDATE SET content = excluded.content, private = excluded.private
        """,
        new NpgsqlParameter<Guid> { TypedValue = memory.Id },
        new NpgsqlParameter<string> { TypedValue = memory.Text.Replace("\0", "") },
        new NpgsqlParameter<bool> { TypedValue = memory.IsPrivate },
        new NpgsqlParameter<DateTimeOffset> { TypedValue = memory.CreatedAt.ToUniversalTime() },
        new NpgsqlParameter<Guid> { TypedValue = memory.SourceMessageId ?? Guid.Empty });

    public Task RemoveAsync(Guid id) => ExecuteAsync(
        "DELETE FROM rookie_memories WHERE id = $1",
        new NpgsqlParameter<Guid> { TypedValue = id });

    public Task<bool> IsEnabledAsync() => RunAsync(async () =>
    {
        await using var command = database.CreateCommand("SELECT value FROM rookie_settings WHERE name = $1");
        command.Parameters.Add(new NpgsqlParameter<string> { TypedValue = EnabledSetting });
        return await command.ExecuteScalarAsync() is not "false";
    });

    public Task SetEnabledAsync(bool enabled) => ExecuteAsync(
        """
        INSERT INTO rookie_settings (name, value) VALUES ($1, $2)
        ON CONFLICT (name) DO UPDATE SET value = excluded.value
        """,
        new NpgsqlParameter<string> { TypedValue = EnabledSetting },
        new NpgsqlParameter<string> { TypedValue = enabled ? "true" : "false" });

    private Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters) => RunAsync(async () =>
    {
        await using var command = database.CreateCommand(sql);
        command.Parameters.AddRange(parameters);
        return await command.ExecuteNonQueryAsync();
    });

    private static async Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        try
        {
            return await work();
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            throw new MemoryStoreException("Could not reach the database.", ex);
        }
    }
}
