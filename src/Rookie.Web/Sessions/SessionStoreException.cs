namespace Rookie.Web.Sessions;

/// <summary>The chats could not be read or written.</summary>
public sealed class SessionStoreException(string message, Exception inner) : Exception(message, inner);
