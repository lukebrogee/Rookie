namespace Rookie.Web.Ollama;

/// <summary>A failure talking to Ollama. The message is safe to show in the chat window.</summary>
public sealed class OllamaException(string message, Exception? inner = null) : Exception(message, inner);
