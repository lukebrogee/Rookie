using System.Collections.Immutable;

namespace Rookie.Web.Sessions;

public sealed record ChatSession(Guid Id, string Title, DateTimeOffset CreatedAt)
{
    public ImmutableList<ChatMessage> Messages { get; init; } = [];
}
