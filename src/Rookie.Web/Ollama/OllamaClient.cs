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

            var hasCounts = part.InputTokens is not null || part.OutputTokens is not null;

            if (thinking.Length > 0 || content.Length > 0 || toolCalls is { Count: > 0 } || hasCounts)
            {
                yield return new OllamaChunk(thinking, content, toolCalls)
                {
                    Model = part.Model,
                    InputTokens = part.InputTokens,
                    OutputTokens = part.OutputTokens,
                };
            }

            if (part.Done)
            {
                yield break;
            }
        }
    }

    public async IAsyncEnumerable<OllamaPullProgress> PullModelAsync(
        string model,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var response = await SendAsync("api/pull", new OllamaPullRequest(model, true), cancellationToken);
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(body);

        while (await ReadLineAsync(reader, cancellationToken) is { } line)
        {
            if (line.Length == 0)
            {
                continue;
            }

            OllamaPullResponse? part;
            try
            {
                part = JsonSerializer.Deserialize<OllamaPullResponse>(line, Json);
            }
            catch (JsonException ex)
            {
                throw new OllamaException("Ollama sent a response Rookie could not read.", ex);
            }

            if (part?.Error is { } error)
            {
                throw new OllamaException($"Ollama returned an error: {error}");
            }

            var status = part?.Status ?? "";
            yield return new OllamaPullProgress(status, part?.Completed, part?.Total);

            if (status == "success")
            {
                yield break;
            }
        }

        throw new OllamaException("The download stopped before it finished.");
    }

    public async Task<string> CompleteAsync(
        IReadOnlyList<OllamaMessage> messages,
        CancellationToken cancellationToken,
        JsonElement? format = null)
    {
        using var response = await PostAsync(messages, tools: null, stream: false, think: false, cancellationToken, format);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        return Parse(text).Message?.Content ?? "";
    }

    private Task<HttpResponseMessage> PostAsync(
        IReadOnlyList<OllamaMessage> messages,
        IReadOnlyList<OllamaTool>? tools,
        bool stream,
        bool think,
        CancellationToken cancellationToken,
        JsonElement? format = null)
    {
        // The title and reply requests must use the same context size, or Ollama reloads the model between them.
        return SendAsync(
            "api/chat",
            new OllamaChatRequest(_options.Model, messages, stream, think, // A structured answer should be the same every time, so it gets no randomness.
                new OllamaRequestOptions(_options.ContextSize, format is null ? null : 0), tools, format),
            cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync<T>(string path, T payload, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload, options: Json) };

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
