namespace Rookie.Web.Memories;

/// <summary>A lasting fact about the user, carried into every chat.</summary>
/// <param name="Id">Identifies the memory.</param>
/// <param name="Text">The fact.</param>
/// <param name="IsPrivate">Learned with web search off, so never shown to the model while it can search.</param>
/// <param name="CreatedAt">When it was saved.</param>
/// <param name="SourceMessageId">The reply it was saved after. Null if typed in Settings.</param>
public sealed record Memory(Guid Id, string Text, bool IsPrivate, DateTimeOffset CreatedAt, Guid? SourceMessageId = null);
