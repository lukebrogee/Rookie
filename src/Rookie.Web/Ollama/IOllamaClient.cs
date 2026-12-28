namespace Rookie.Web.Ollama;

public interface IOllamaClient
{
    /// <summary>Streams a reply piece by piece. The model may ask for one of the tools instead of answering.</summary>
    IAsyncEnumerable<OllamaChunk> StreamChatAsync(
        IReadOnlyList<OllamaMessage> messages,
        IReadOnlyList<OllamaTool>? tools,
        CancellationToken cancellationToken);

    /// <summary>Returns a whole short answer at once, with thinking off.</summary>
    Task<string> CompleteAsync(IReadOnlyList<OllamaMessage> messages, CancellationToken cancellationToken);
}
