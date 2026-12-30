using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rookie.Web.Ollama;

/// <summary>One message of the history sent to Ollama.</summary>
public sealed record OllamaMessage(string Role, string Content)
{
    public string? Thinking { get; init; }

    /// <summary>Tools the assistant asked to run.</summary>
    [JsonPropertyName("tool_calls")]
    public IReadOnlyList<OllamaToolCall>? ToolCalls { get; init; }

    /// <summary>On a "tool" message, which tool this is the result of.</summary>
    [JsonPropertyName("tool_name")]
    public string? ToolName { get; init; }
}

/// <summary>One piece of a streamed reply.</summary>
/// <remarks>The token counts arrive on the last piece of an answer.</remarks>
public sealed record OllamaChunk(string Thinking, string Content, IReadOnlyList<OllamaToolCall>? ToolCalls = null)
{
    public string? Model { get; init; }

    public int? InputTokens { get; init; }

    public int? OutputTokens { get; init; }
}

public sealed record OllamaToolCall(OllamaFunctionCall Function);

public sealed record OllamaFunctionCall(string Name, JsonElement Arguments);

/// <summary>One step of a model download.</summary>
public sealed record OllamaPullProgress(string Status, long? Completed = null, long? Total = null);

internal sealed record OllamaPullRequest(string Model, bool Stream);

internal sealed record OllamaPullResponse(string? Status, long? Completed, long? Total, string? Error);

/// <summary>A tool offered to the model.</summary>
public sealed record OllamaTool(string Type, OllamaToolFunction Function);

public sealed record OllamaToolFunction(string Name, string Description, JsonElement Parameters);

internal sealed record OllamaChatRequest(
    string Model,
    IReadOnlyList<OllamaMessage> Messages,
    bool Stream,
    bool Think,
    OllamaRequestOptions Options,
    IReadOnlyList<OllamaTool>? Tools = null,
    JsonElement? Format = null);

internal sealed record OllamaRequestOptions(
    [property: JsonPropertyName("num_ctx")] int ContextSize,
    double? Temperature = null);

internal sealed record OllamaChatResponse(
    OllamaResponseMessage? Message,
    bool Done,
    string? Error,
    string? Model = null,
    [property: JsonPropertyName("prompt_eval_count")] int? InputTokens = null,
    [property: JsonPropertyName("eval_count")] int? OutputTokens = null);

internal sealed record OllamaResponseMessage(
    string? Content,
    string? Thinking,
    [property: JsonPropertyName("tool_calls")] List<OllamaToolCall>? ToolCalls);
