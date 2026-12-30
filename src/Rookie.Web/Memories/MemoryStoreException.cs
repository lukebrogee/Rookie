namespace Rookie.Web.Memories;

/// <summary>The memories could not be read or written.</summary>
public sealed class MemoryStoreException(string message, Exception inner) : Exception(message, inner);
