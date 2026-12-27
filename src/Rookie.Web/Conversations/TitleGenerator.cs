using Rookie.Web.Ollama;

namespace Rookie.Web.Conversations;

/// <summary>Asks the model for a short session title.</summary>
public sealed class TitleGenerator(IOllamaClient ollama, ILogger<TitleGenerator> logger)
{
    private const string Instruction =
        "Write a 3-6 word title for a chat that starts with the user message below. " +
        "Reply with the title only, no quotes or punctuation at the end. Do not answer the message.";

    private const int MaxTitleLength = 60;
    private const int MaxPromptLength = 2000;

    /// <summary>Never throws: falls back to the start of the message.</summary>
    public async Task<string> GenerateAsync(string firstMessage, CancellationToken cancellationToken)
    {
        try
        {
            var prompt = firstMessage.Length > MaxPromptLength ? firstMessage[..MaxPromptLength] : firstMessage;
            var raw = await ollama.CompleteAsync(
                [new OllamaMessage("system", Instruction), new OllamaMessage("user", prompt)],
                cancellationToken);

            return Clean(raw) ?? Fallback(firstMessage);
        }
        catch (Exception ex) when (ex is OllamaException or OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not generate a title");
            return Fallback(firstMessage);
        }
    }

    /// <summary>Tidies the model's answer. Returns null if it does not look like a title.</summary>
    public static string? Clean(string raw)
    {
        var title = raw.Trim().Split('\n')[0].Trim().Trim('"', '\'', '*', '#', ' ').TrimEnd('.', ':', '!').Trim();
        var words = title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

        return title.Length is 0 or > MaxTitleLength || words > 10 ? null : title;
    }

    public static string Fallback(string message)
    {
        var text = string.Join(' ', message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= 40 ? text : text[..40].TrimEnd() + "…";
    }
}
