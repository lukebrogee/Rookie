using Microsoft.Extensions.Logging.Abstractions;
using Rookie.Tests.Conversations;
using Rookie.Web.Memories;

namespace Rookie.Tests.Memories;

public class MemoryServiceTests
{
    private readonly FakeOllamaClient _ollama = new();
    private readonly MemoryService _memory;

    public MemoryServiceTests() => _memory = new MemoryService(
        new InMemoryMemoryStore(),
        new MemoryExtractor(_ollama, NullLogger<MemoryExtractor>.Instance),
        TimeProvider.System);

    [Theory]
    [InlineData("")]
    [InlineData("Bank password is hunter2")]
    [InlineData("Their API key is abc")]
    [InlineData("PIN is 1234")]
    public async Task Add_RejectsBlankAndSecrets(string fact) =>
        Assert.False(await _memory.AddAsync(fact, isPrivate: false));

    [Fact]
    public async Task Add_SkipsRepeats_AndAPublicRepeatMakesItPublic()
    {
        Assert.True(await _memory.AddAsync("Has a dog.", isPrivate: true));
        Assert.False(await _memory.AddAsync("has a dog", isPrivate: true));
        Assert.True(await _memory.AddAsync("Has a dog", isPrivate: false));

        Assert.False(Assert.Single(await _memory.ListAsync()).IsPrivate);
    }

    [Fact]
    public async Task Add_StopsAtTheLimit()
    {
        for (var i = 0; i < MemoryService.MaxMemories; i++)
        {
            await _memory.AddAsync($"Fact {i}", isPrivate: false);
        }

        Assert.False(await _memory.AddAsync("One too many", isPrivate: false));
    }

    [Fact]
    public async Task Learn_IgnoresAnUnreadableAnswer()
    {
        _ollama.Facts = "not json";

        await _memory.LearnAsync("Hi", isPrivate: false, Guid.NewGuid(), CancellationToken.None);

        Assert.Empty(await _memory.ListAsync());
    }

    [Fact]
    public async Task Forget_RemovesOneOrAll()
    {
        await _memory.AddAsync("One", isPrivate: false);
        await _memory.AddAsync("Two", isPrivate: false);

        await _memory.RemoveAsync((await _memory.ListAsync())[0].Id);
        Assert.Single(await _memory.ListAsync());

        await _memory.ClearAsync();
        Assert.Empty(await _memory.ListAsync());
    }
}
