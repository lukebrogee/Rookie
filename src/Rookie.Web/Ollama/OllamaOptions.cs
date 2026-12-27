namespace Rookie.Web.Ollama;

/// <summary>Settings from the "Ollama" section of appsettings.json or Ollama__* environment variables.</summary>
public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    public string BaseUrl { get; set; } = "http://localhost:11434";

    public string Model { get; set; } = "qwen3.5:4b";

    /// <summary>Ask the model for its reasoning. Set to false for models that do not support thinking.</summary>
    public bool Think { get; set; } = true;

    /// <summary>Context window in tokens (Ollama's num_ctx).</summary>
    public int ContextSize { get; set; } = 8192;

    /// <summary>How long to wait for Ollama to start answering, including model loading.</summary>
    public int TimeoutMinutes { get; set; } = 10;
}
