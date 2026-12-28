using Microsoft.Extensions.Options;
using Rookie.Web.Ollama;

namespace Rookie.Web.ModelUpdates;

/// <summary>
/// Downloads the newest version of the configured model. One instance serves the whole app,
/// so the download carries on if the settings page is closed.
/// </summary>
public sealed class ModelUpdateService(
    IOllamaClient ollama,
    IOptions<OllamaOptions> options,
    ILogger<ModelUpdateService> logger)
{
    private int _running;

    public event Action? Changed;

    /// <summary>Only the configured model can be updated; nothing typed in the browser reaches Ollama.</summary>
    public string Model => options.Value.Model;

    public bool IsRunning => _running == 1;

    public string Status { get; private set; } = "";

    /// <summary>Progress of the file being downloaded, when known.</summary>
    public int? Percent { get; private set; }

    public bool Failed { get; private set; }

    /// <summary>Does nothing if an update is already running.</summary>
    public async Task UpdateAsync()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            return;
        }

        Failed = false;
        Report("Starting…", null);

        try
        {
            await foreach (var step in ollama.PullModelAsync(Model, CancellationToken.None))
            {
                Report(step.Status, step.Total > 0 ? (int)(100 * (step.Completed ?? 0) / step.Total.Value) : null);
            }

            Status = $"{Model} is up to date.";
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Model update failed");
            Failed = true;
            Status = ex is OllamaException ? ex.Message : "Something went wrong. Check Rookie's log.";
        }
        finally
        {
            Percent = null;
            Interlocked.Exchange(ref _running, 0);
            Changed?.Invoke();
        }
    }

    private void Report(string status, int? percent)
    {
        if (status == Status && percent == Percent)
        {
            return;
        }

        Status = status;
        Percent = percent;
        Changed?.Invoke();
    }
}
