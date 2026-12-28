using System.Text.Json;

namespace Rookie.Web.Ollama;

public interface IOllamaClient
{
    /// <summary>Streams a reply piece by piece. The model may ask for one of the tools instead of answering.</summary>
    IAsyncEnumerable<OllamaChunk> StreamChatAsync(
        IReadOnlyList<OllamaMessage> messages,
        IReadOnlyList<OllamaTool>? tools,
        CancellationToken cancellationToken);

    /// <summary>Downloads the newest version of a model, reporting progress. Ends with status "success".</summary>
    IAsyncEnumerable<OllamaPullProgress> PullModelAsync(string model, CancellationToken cancellationToken);

    /// <summary>Returns a whole short answer at once, with thinking off.</summary>
    /// <param name="messages">What to send.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <param name="format">A JSON schema the answer must follow.</param>
    Task<string> CompleteAsync(
        IReadOnlyList<OllamaMessage> messages,
        CancellationToken cancellationToken,
        JsonElement? format = null);
}
