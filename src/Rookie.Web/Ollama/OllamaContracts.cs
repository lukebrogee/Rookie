using System.Text.Json.Serialization;

namespace Rookie.Web.Ollama;

/// <summary>One message of the history sent to Ollama.</summary>
public sealed record OllamaMessage(string Role, string Content);

/// <summary>One piece of a streamed reply.</summary>
public sealed record OllamaChunk(string Thinking, string Content);

internal sealed record OllamaChatRequest(
    string Model,
    IReadOnlyList<OllamaMessage> Messages,
    bool Stream,
    bool Think,
    OllamaRequestOptions Options);

internal sealed record OllamaRequestOptions([property: JsonPropertyName("num_ctx")] int ContextSize);

internal sealed record OllamaChatResponse(OllamaResponseMessage? Message, bool Done, string? Error);

internal sealed record OllamaResponseMessage(string? Content, string? Thinking);
