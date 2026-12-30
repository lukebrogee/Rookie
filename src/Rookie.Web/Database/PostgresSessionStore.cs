using System.Collections.Immutable;
using Npgsql;
using NpgsqlTypes;
using Rookie.Web.Sessions;

namespace Rookie.Web.Database;

/// <summary>Keeps chats in PostgreSQL. The tables are described in schema.sql.</summary>
public sealed class PostgresSessionStore(NpgsqlDataSource database) : ISessionStore
{
    public Task<IReadOnlyList<ChatSession>> ListAsync() => RunAsync<IReadOnlyList<ChatSession>>(async () =>
    {
        await using var command = database.CreateCommand(
            "SELECT id, title, created_at FROM rookie_chat_sessions WHERE NOT is_archived ORDER BY created_at DESC, id DESC");
        await using var row = await command.ExecuteReaderAsync();

        var sessions = new List<ChatSession>();
        while (await row.ReadAsync())
        {
            sessions.Add(ReadSession(row));
        }

        return sessions;
    });

    public Task<ChatSession?> GetAsync(Guid id) => RunAsync(async () =>
    {
        await using var batch = database.CreateBatch();
        batch.BatchCommands.Add(Command(
            "SELECT id, title, created_at FROM rookie_chat_sessions WHERE id = $1", Value(id)));
        batch.BatchCommands.Add(Command(
            """
            SELECT id, role, content, private, created_at, model, input_tokens, output_tokens, metadata::text
            FROM rookie_chat_messages WHERE session_id = $1 ORDER BY created_at, id
            """,
            Value(id)));
        await using var row = await batch.ExecuteReaderAsync();

        if (!await row.ReadAsync())
        {
            return null;
        }

        var session = ReadSession(row);
        await row.NextResultAsync();

        var messages = ImmutableList.CreateBuilder<ChatMessage>();
        while (await row.ReadAsync())
        {
            messages.Add(ReadMessage(row));
        }

        return session with { Messages = messages.ToImmutable() };
    });

    public Task CreateAsync(ChatSession session) => ExecuteAsync(
    [
        Command(
            "INSERT INTO rookie_chat_sessions (id, title, created_at, updated_at) VALUES ($1, $2, $3, $3)",
            Value(session.Id), Value(Clean(session.Title)), Value(session.CreatedAt.ToUniversalTime())),
        .. session.Messages.Select(message => Insert(session.Id, message)),
    ]);

    public Task RenameAsync(Guid sessionId, string title) => ExecuteAsync(
    [
        Command(
            "UPDATE rookie_chat_sessions SET title = $2, updated_at = now() WHERE id = $1",
            Value(sessionId), Value(Clean(title))),
    ]);

    public Task SetArchivedAsync(Guid sessionId, bool archived) => ExecuteAsync(
    [
        Command(
            "UPDATE rookie_chat_sessions SET is_archived = $2, updated_at = now() WHERE id = $1",
            Value(sessionId), Value(archived)),
    ]);

    public Task AddMessagesAsync(Guid sessionId, IReadOnlyList<ChatMessage> messages) =>
        ExecuteAsync([Touch(sessionId), .. messages.Select(message => Insert(sessionId, message))]);

    public Task UpdateMessageAsync(Guid sessionId, ChatMessage message) => ExecuteAsync(
    [
        Touch(sessionId),
        Command(
            """
            UPDATE rookie_chat_messages
            SET kind = $3, content = $4, model = $5, input_tokens = $6, output_tokens = $7, metadata = $8
            WHERE id = $1 AND session_id = $2
            """,
            Value(message.Id), Value(sessionId), Value(Kind(message)), Value(Clean(message.Content)),
            Text(message.Model), Number(message.InputTokens), Number(message.OutputTokens), Metadata(message)),
    ]);

    private static NpgsqlBatchCommand Insert(Guid sessionId, ChatMessage message) => Command(
        """
        INSERT INTO rookie_chat_messages
            (id, session_id, kind, role, content, private, created_at, model, input_tokens, output_tokens, metadata)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11)
        """,
        Value(message.Id), Value(sessionId), Value(Kind(message)),
        Value(message.Role == ChatRole.User ? "user" : "assistant"), Value(Clean(message.Content)),
        Value(message.IsPrivate), Value(message.CreatedAt.ToUniversalTime()),
        Text(message.Model), Number(message.InputTokens), Number(message.OutputTokens), Metadata(message));

    /// <summary>Marks the session as used just now.</summary>
    private static NpgsqlBatchCommand Touch(Guid sessionId) =>
        Command("UPDATE rookie_chat_sessions SET updated_at = now() WHERE id = $1", Value(sessionId));

    private static ChatSession ReadSession(NpgsqlDataReader row) =>
        new(row.GetGuid(0), row.GetString(1), row.GetFieldValue<DateTimeOffset>(2));

    private static ChatMessage ReadMessage(NpgsqlDataReader row) => MessageMetadata.Apply(
        new ChatMessage(row.GetGuid(0), row.GetString(1) == "user" ? ChatRole.User : ChatRole.Assistant, row.GetString(2))
        {
            IsPrivate = row.GetBoolean(3),
            CreatedAt = row.GetFieldValue<DateTimeOffset>(4),
            Model = row.IsDBNull(5) ? null : row.GetString(5),
            InputTokens = row.IsDBNull(6) ? null : row.GetInt32(6),
            OutputTokens = row.IsDBNull(7) ? null : row.GetInt32(7),
        },
        row.IsDBNull(8) ? null : row.GetString(8));

    private static string Kind(ChatMessage message) => message.Status == MessageStatus.Failed ? "error" : "text";

    /// <summary>PostgreSQL cannot store the null character.</summary>
    private static string Clean(string text) => text.Replace("\0", "");

    private static NpgsqlParameter Value<T>(T value) => new NpgsqlParameter<T> { TypedValue = value };

    private static NpgsqlParameter Text(string? value) => Optional(value, NpgsqlDbType.Text);

    private static NpgsqlParameter Number(int? value) => Optional(value, NpgsqlDbType.Integer);

    private static NpgsqlParameter Metadata(ChatMessage message) => Optional(MessageMetadata.Write(message), NpgsqlDbType.Jsonb);

    private static NpgsqlParameter Optional(object? value, NpgsqlDbType type) =>
        new() { Value = value ?? DBNull.Value, NpgsqlDbType = type };

    private static NpgsqlBatchCommand Command(string sql, params NpgsqlParameter[] parameters)
    {
        var command = new NpgsqlBatchCommand(sql);
        command.Parameters.AddRange(parameters);
        return command;
    }

    /// <summary>Runs the commands together: all of them take effect, or none.</summary>
    private Task ExecuteAsync(IReadOnlyList<NpgsqlBatchCommand> commands) => RunAsync(async () =>
    {
        await using var batch = database.CreateBatch();
        foreach (var command in commands)
        {
            batch.BatchCommands.Add(command);
        }

        return await batch.ExecuteNonQueryAsync();
    });

    private static async Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        try
        {
            return await work();
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            throw new SessionStoreException("Could not reach the database.", ex);
        }
    }
}
