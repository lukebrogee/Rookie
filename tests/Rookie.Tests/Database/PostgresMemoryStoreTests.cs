using Npgsql;
using Rookie.Web.Database;
using Rookie.Web.Memories;

namespace Rookie.Tests.Database;

public class PostgresMemoryStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [PostgresFact]
    public async Task SavesUpdatesAndRemoves_WithoutASourceMessageThatWasNeverSaved()
    {
        await using var database = await TestDatabase.OpenAsync();
        var store = new PostgresMemoryStore(database);
        var memory = new Memory(Guid.CreateVersion7(), "Likes chess", true, Start, Guid.CreateVersion7());

        await store.SaveAsync(memory);
        await store.SaveAsync(memory with { IsPrivate = false });

        var saved = Assert.Single(await store.ListAsync(), m => m.Id == memory.Id);
        Assert.Equal(memory with { IsPrivate = false, SourceMessageId = null }, saved);

        await store.RemoveAsync(memory.Id);
        Assert.DoesNotContain(await store.ListAsync(), m => m.Id == memory.Id);
    }

    [PostgresFact]
    public async Task RemembersTheSwitch()
    {
        await using var database = await TestDatabase.OpenAsync();
        var store = new PostgresMemoryStore(database);

        await store.SetEnabledAsync(false);
        Assert.False(await new PostgresMemoryStore(database).IsEnabledAsync());

        await store.SetEnabledAsync(true);
        Assert.True(await store.IsEnabledAsync());
    }

    [Fact]
    public async Task UnreachableDatabase_GivesAStoreException()
    {
        await using var database = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Username=nobody;Timeout=3");

        await Assert.ThrowsAsync<MemoryStoreException>(() => new PostgresMemoryStore(database).ListAsync());
    }
}
