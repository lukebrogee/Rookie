namespace Rookie.Web.Ollama;

public interface IOllamaClient
{
    /// <summary>Streams a reply piece by piece.</summary>
    IAsyncEnumerable<OllamaChunk> StreamChatAsync(IReadOnlyList<OllamaMessage> messages, CancellationToken cancellationToken);

    /// <summary>Returns a whole short answer at once, with thinking off.</summary>
    Task<string> CompleteAsync(IReadOnlyList<OllamaMessage> messages, CancellationToken cancellationToken);
}
