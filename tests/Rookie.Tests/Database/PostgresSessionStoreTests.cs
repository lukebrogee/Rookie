using Npgsql;
using Rookie.Web.Database;
using Rookie.Web.Sessions;

namespace Rookie.Tests.Database;

public class PostgresSessionStoreTests
{
    // PostgreSQL keeps microseconds, so the test times have to as well.
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static async Task<(PostgresSessionStore Store, NpgsqlDataSource Database)> OpenAsync()
    {
        var database = await TestDatabase.OpenAsync();
        return (new PostgresSessionStore(database), database);
    }

    private static ChatSession NewSession(string title) => new(Guid.CreateVersion7(), title, Start)
    {
        Messages =
        [
            new(Guid.CreateVersion7(), ChatRole.User, "Question\0?") { IsPrivate = true, CreatedAt = Start },
            new(Guid.CreateVersion7(), ChatRole.Assistant, "")
            {
                Status = MessageStatus.Waiting,
                CreatedAt = Start + TimeSpan.FromMicroseconds(1),
            },
        ],
    };

    [PostgresFact]
    public async Task SavesAndReadsBackAWholeReply()
    {
        var (store, database) = await OpenAsync();
        await using var _ = database;
        var session = NewSession("Round trip");
        await store.CreateAsync(session);
        var reply = session.Messages[1] with
        {
            Content = "Answer",
            Thinking = "Hmm",
            Status = MessageStatus.Failed,
            Error = "Broke",
            Searches = ["query"],
            SearchError = "Slow",
            Sources = [new SearchSource("Page", "https://example.com/")],
            Model = "test-model",
            InputTokens = 120,
            OutputTokens = 30,
        };

        await store.UpdateMessageAsync(session.Id, reply);
        var read = (await store.GetAsync(session.Id))!;

        Assert.Equal("Question?", read.Messages[0].Content);
        Assert.True(read.Messages[0].IsPrivate);
        Assert.Null(read.Messages[0].InputTokens);
        var saved = read.Messages[1];
        Assert.Equal(reply with { Searches = saved.Searches, Sources = saved.Sources }, saved);
        Assert.Equal(reply.Searches, saved.Searches);
        Assert.Equal(reply.Sources, saved.Sources);

        await using var kind = database.CreateCommand("SELECT kind FROM rookie_chat_messages WHERE id = $1");
        kind.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = reply.Id });
        Assert.Equal("error", await kind.ExecuteScalarAsync());
    }

    [PostgresFact]
    public async Task UnfinishedReply_ReadsAsStopped()
    {
        var (store, database) = await OpenAsync();
        await using var _ = database;
        var session = NewSession("Interrupted");

        await store.CreateAsync(session);

        Assert.Equal(MessageStatus.Stopped, (await store.GetAsync(session.Id))!.Messages[1].Status);
    }

    [PostgresFact]
    public async Task RenamesArchivesAndAddsMessages()
    {
        var (store, database) = await OpenAsync();
        await using var _ = database;
        var session = NewSession("Before");
        await store.CreateAsync(session);

        await store.RenameAsync(session.Id, "After");
        await store.AddMessagesAsync(
            session.Id,
            [new(Guid.CreateVersion7(), ChatRole.User, "More") { CreatedAt = Start.AddMinutes(1) }]);

        var listed = Assert.Single(await store.ListAsync(), s => s.Id == session.Id);
        Assert.Equal("After", listed.Title);
        Assert.Empty(listed.Messages);
        Assert.Equal("More", (await store.GetAsync(session.Id))!.Messages[^1].Content);

        await store.SetArchivedAsync(session.Id, true);
        Assert.DoesNotContain(await store.ListAsync(), s => s.Id == session.Id);
    }

    [PostgresFact]
    public async Task UnknownSession_IsNull()
    {
        var (store, database) = await OpenAsync();
        await using var _ = database;

        Assert.Null(await store.GetAsync(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task UnreachableDatabase_GivesAStoreException()
    {
        await using var database = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Username=nobody;Timeout=3");

        await Assert.ThrowsAsync<SessionStoreException>(() => new PostgresSessionStore(database).ListAsync());
    }
}
