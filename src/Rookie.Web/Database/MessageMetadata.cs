using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Rookie.Web.Sessions;

namespace Rookie.Web.Database;

/// <summary>What a message carries beyond its own columns, stored as JSON in "metadata".</summary>
internal sealed record MessageMetadata
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    public string? Thinking { get; init; }

    public MessageStatus Status { get; init; }

    public string? Error { get; init; }

    public ImmutableList<string>? Searches { get; init; }

    public string? SearchError { get; init; }

    public ImmutableList<SearchSource>? Sources { get; init; }

    /// <summary>Null when the message has nothing extra, as with most of the user's own.</summary>
    public static string? Write(ChatMessage message)
    {
        var json = JsonSerializer.Serialize(
            new MessageMetadata
            {
                Thinking = message.Thinking.Length > 0 ? message.Thinking : null,
                Status = message.Status,
                Error = message.Error,
                Searches = message.Searches.IsEmpty ? null : message.Searches,
                SearchError = message.SearchError,
                Sources = message.Sources.IsEmpty ? null : message.Sources,
            },
            Json);

        // PostgreSQL cannot store the null character.
        return json == "{}" ? null : json.Replace("\\u0000", "");
    }

    public static ChatMessage Apply(ChatMessage message, string? json)
    {
        var extra = json is null ? new MessageMetadata() : JsonSerializer.Deserialize<MessageMetadata>(json, Json)!;

        // A reply that was never finished, for example because Rookie restarted, shows as stopped.
        var status = extra.Status is MessageStatus.Waiting or MessageStatus.Streaming ? MessageStatus.Stopped : extra.Status;

        return message with
        {
            Thinking = extra.Thinking ?? "",
            Status = status,
            Error = extra.Error,
            Searches = extra.Searches ?? [],
            SearchError = extra.SearchError,
            Sources = extra.Sources ?? [],
        };
    }
}
