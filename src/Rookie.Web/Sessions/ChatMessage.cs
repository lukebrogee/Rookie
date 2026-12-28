using System.Collections.Immutable;

namespace Rookie.Web.Sessions;

/// <summary>Immutable, so the screen can read it while a reply is still being written.</summary>
public sealed record ChatMessage(Guid Id, ChatRole Role, string Content)
{
    /// <summary>Sent with web search turned off. Never shown to the model while it can search.</summary>
    public bool IsPrivate { get; init; }

    public string Thinking { get; init; } = "";

    public MessageStatus Status { get; init; } = MessageStatus.Complete;

    /// <summary>Why the reply failed, when <see cref="Status"/> is Failed.</summary>
    public string? Error { get; init; }

    /// <summary>What was searched for while writing this reply.</summary>
    public ImmutableList<string> Searches { get; init; } = [];

    /// <summary>True while the latest search is running.</summary>
    public bool IsSearching { get; init; }

    public string? SearchError { get; init; }

    public ImmutableList<SearchSource> Sources { get; init; } = [];
}
