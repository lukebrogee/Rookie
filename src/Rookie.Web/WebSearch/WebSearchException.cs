namespace Rookie.Web.WebSearch;

/// <summary>A search that failed. The message is safe to show in the chat window.</summary>
public sealed class WebSearchException(string message, Exception? inner = null) : Exception(message, inner);
