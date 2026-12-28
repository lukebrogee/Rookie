using System.Runtime.CompilerServices;
using Rookie.Web.Ollama;

namespace Rookie.Tests.Conversations;

internal sealed class FakeOllamaClient : IOllamaClient
{
    public List<string> Calls { get; } = [];

    public List<IReadOnlyList<OllamaMessage>> Histories { get; } = [];

    public Func<CancellationToken, Task<string>> Title { get; set; } = _ => Task.FromResult("A Short Test Title");

    public List<IReadOnlyList<OllamaTool>?> Tools { get; } = [];

    public Func<CancellationToken, IAsyncEnumerable<OllamaChunk>> Reply { get; set; } = _ => Chunks(new OllamaChunk("", "Hello"));

    public Task<string> CompleteAsync(IReadOnlyList<OllamaMessage> messages, CancellationToken cancellationToken)
    {
        Calls.Add("title");
        return Title(cancellationToken);
    }

    public IAsyncEnumerable<OllamaChunk> StreamChatAsync(
        IReadOnlyList<OllamaMessage> messages,
        IReadOnlyList<OllamaTool>? tools,
        CancellationToken cancellationToken)
    {
        Tools.Add(tools);
        Calls.Add("reply");
        Histories.Add(messages);
        return Reply(cancellationToken);
    }

    public static async IAsyncEnumerable<OllamaChunk> Chunks(params OllamaChunk[] chunks)
    {
        foreach (var chunk in chunks)
        {
            await Task.Yield();
            yield return chunk;
        }
    }

    /// <summary>Sends one piece, then waits until cancelled.</summary>
    public static async IAsyncEnumerable<OllamaChunk> Endless(
        TaskCompletionSource started,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return new OllamaChunk("", "Partial");
        started.SetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }
}
