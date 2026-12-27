namespace Rookie.Web.Conversations;

/// <param name="SessionId">The session the message went to.</param>
/// <param name="Completion">Finishes when the reply has ended, however it ended.</param>
public sealed record SendResult(Guid SessionId, Task Completion);
