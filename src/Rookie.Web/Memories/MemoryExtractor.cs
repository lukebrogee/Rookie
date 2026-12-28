using System.Text.Json;
using Rookie.Web.Ollama;

namespace Rookie.Web.Memories;

/// <summary>Asks the model whether a message says anything worth remembering.</summary>
public sealed class MemoryExtractor(IOllamaClient ollama, ILogger<MemoryExtractor> logger)
{
    // Small wording changes swing the results a lot; retest on the model after editing (docs/memory.md).
    private const string Instruction =
        "Extract lasting facts about the user from their message, such as name, preferences, work, family, pets, " +
        "interests or ongoing projects. Write each fact as a short plain sentence starting with 'The user'. " +
        "Do not include passwords, keys or other secrets, passing moods, or anything about the question itself. " +
        "Reply only with JSON.";

    private const int MaxMessageLength = 4000;

    private static readonly JsonElement Format = JsonSerializer.SerializeToElement(new
    {
        type = "object",
        properties = new { facts = new { type = "array", items = new { type = "string" } } },
        required = new[] { "facts" },
    });

    /// <summary>Never throws: a failure just means nothing is learned from this message.</summary>
    public async Task<IReadOnlyList<string>> ExtractAsync(string message, CancellationToken cancellationToken)
    {
        try
        {
            var text = message.Length > MaxMessageLength ? message[..MaxMessageLength] : message;
            var answer = await ollama.CompleteAsync(
                [new OllamaMessage("system", Instruction), new OllamaMessage("user", text)],
                cancellationToken,
                Format);

            return JsonSerializer.Deserialize<Answer>(answer, JsonSerializerOptions.Web)?.Facts ?? [];
        }
        catch (Exception ex) when (ex is OllamaException or JsonException or OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not look for memories");
            return [];
        }
    }

    private sealed record Answer(List<string>? Facts);
}
