using Rookie.Web.Sessions;

namespace Rookie.Web.Conversations;

/// <summary>Decides which links each reply may offer.</summary>
public static class SearchedLinks
{
    /// <summary>
    /// Pairs each message with its allowed links: null (any web link) until the chat has searched.
    /// From then on only addresses the searches returned, because a web page's instructions
    /// stay in the history and can affect later replies too.
    /// </summary>
    public static IEnumerable<(ChatMessage Message, IReadOnlySet<string>? AllowedLinks)> ForEachMessage(
        IEnumerable<ChatMessage> messages)
    {
        HashSet<string>? allowed = null;
        foreach (var message in messages)
        {
            if (message.Searches.Count > 0)
            {
                allowed = allowed is null ? [] : [.. allowed];
                allowed.UnionWith(message.Sources.Select(s => s.Url));
            }

            yield return (message, allowed);
        }
    }
}
