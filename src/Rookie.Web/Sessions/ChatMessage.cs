namespace Rookie.Web.Sessions;

/// <summary>Immutable, so the screen can read it while a reply is still being written.</summary>
public sealed record ChatMessage(Guid Id, ChatRole Role, string Content)
{
    public string Thinking { get; init; } = "";

    public MessageStatus Status { get; init; } = MessageStatus.Complete;

    /// <summary>Why the reply failed, when <see cref="Status"/> is Failed.</summary>
    public string? Error { get; init; }
}
