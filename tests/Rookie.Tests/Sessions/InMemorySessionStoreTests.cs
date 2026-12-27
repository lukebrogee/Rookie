using Rookie.Web.Sessions;

namespace Rookie.Tests.Sessions;

public class InMemorySessionStoreTests
{
    [Fact]
    public async Task List_ReturnsNewestFirst_AndSaveReplaces()
    {
        var store = new InMemorySessionStore();
        var older = new ChatSession(Guid.NewGuid(), "Older", DateTimeOffset.UnixEpoch);
        var newer = new ChatSession(Guid.NewGuid(), "Newer", DateTimeOffset.UnixEpoch.AddDays(1));

        await store.SaveAsync(older);
        await store.SaveAsync(newer);
        await store.SaveAsync(older with { Title = "Renamed" });

        Assert.Equal(["Newer", "Renamed"], (await store.ListAsync()).Select(s => s.Title));
    }
}
