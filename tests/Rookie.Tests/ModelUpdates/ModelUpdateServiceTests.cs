using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Rookie.Tests.Conversations;
using Rookie.Web.ModelUpdates;
using Rookie.Web.Ollama;

namespace Rookie.Tests.ModelUpdates;

public class ModelUpdateServiceTests
{
    private readonly FakeOllamaClient _ollama = new();

    private ModelUpdateService Service() =>
        new(_ollama, Options.Create(new OllamaOptions { Model = "test-model" }), NullLogger<ModelUpdateService>.Instance);

    [Fact]
    public async Task Update_PullsTheConfiguredModel()
    {
        var service = Service();

        await service.UpdateAsync();

        Assert.Equal(["test-model"], _ollama.Pulled);
        Assert.False(service.IsRunning);
        Assert.False(service.Failed);
        Assert.Equal("test-model is up to date.", service.Status);
    }

    [Fact]
    public async Task Update_ShowsWhyItFailed()
    {
        _ollama.Pull = () => throw new OllamaException("No space left.");
        var service = Service();

        await service.UpdateAsync();

        Assert.True(service.Failed);
        Assert.False(service.IsRunning);
        Assert.Equal("No space left.", service.Status);
    }
}
