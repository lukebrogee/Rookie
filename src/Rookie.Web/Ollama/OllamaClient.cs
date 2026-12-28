using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Rookie.Web.Ollama;

/// <summary>Calls Ollama's POST /api/chat.</summary>
public sealed class OllamaClient(HttpClient http, IOptions<OllamaOptions> options) : IOllamaClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly OllamaOptions _options = options.Value;

    public async IAsyncEnumerable<OllamaChunk> StreamChatAsync(
        IReadOnlyList<OllamaMessage> messages,
        IReadOnlyList<OllamaTool>? tools,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var response = await PostAsync(messages, tools, stream: true, _options.Think, cancellationToken);
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(body);

        // Ollama sends one JSON object per line; the last one has "done": true.
        while (true)
        {
            var line = await ReadLineAsync(reader, cancellationToken)
                ?? throw new OllamaException("The reply was cut off before it finished.");

            if (line.Length == 0)
            {
                continue;
            }

            var part = Parse(line);
            var thinking = part.Message?.Thinking ?? "";
            var content = part.Message?.Content ?? "";

            var toolCalls = part.Message?.ToolCalls;

            if (thinking.Length > 0 || content.Length > 0 || toolCalls is { Count: > 0 })
            {
                yield return new OllamaChunk(thinking, content, toolCalls);
            }

            if (part.Done)
            {
                yield break;
            }
        }
    }

    public async Task<string> CompleteAsync(IReadOnlyList<OllamaMessage> messages, CancellationToken cancellationToken)
    {
        using var response = await PostAsync(messages, tools: null, stream: false, think: false, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        return Parse(text).Message?.Content ?? "";
    }

    private async Task<HttpResponseMessage> PostAsync(
        IReadOnlyList<OllamaMessage> messages,
        IReadOnlyList<OllamaTool>? tools,
        bool stream,
        bool think,
        CancellationToken cancellationToken)
    {
        // The title and reply requests must use the same context size, or Ollama reloads the model between them.
        var request = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = JsonContent.Create(
                new OllamaChatRequest(_options.Model, messages, stream, think, new OllamaRequestOptions(_options.ContextSize), tools),
                options: Json),
        };

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new OllamaException($"Could not reach Ollama at {_options.BaseUrl}. Is it running?", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new OllamaException($"Ollama did not answer within {_options.TimeoutMinutes} minutes.", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            using (response)
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new OllamaException($"Ollama returned an error ({(int)response.StatusCode}): {ErrorText(text)}");
            }
        }

        return response;
    }

    private static async Task<string?> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadLineAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            throw new OllamaException("Lost the connection to Ollama while it was replying.", ex);
        }
    }

    private static OllamaChatResponse Parse(string json)
    {
        OllamaChatResponse? part;
        try
        {
            part = JsonSerializer.Deserialize<OllamaChatResponse>(json, Json);
        }
        catch (JsonException ex)
        {
            throw new OllamaException("Ollama sent a response Rookie could not read.", ex);
        }

        if (part is null)
        {
            throw new OllamaException("Ollama sent an empty response.");
        }

        return part.Error is null ? part : throw new OllamaException($"Ollama returned an error: {part.Error}");
    }

    private static string ErrorText(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<OllamaChatResponse>(body, Json)?.Error ?? body;
        }
        catch (JsonException)
        {
            return body;
        }
    }
}
