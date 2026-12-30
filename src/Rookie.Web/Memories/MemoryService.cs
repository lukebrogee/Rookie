using System.Text.RegularExpressions;

namespace Rookie.Web.Memories;

/// <summary>Saves, lists and forgets memories. One instance serves the whole app.</summary>
public sealed partial class MemoryService(IMemoryStore store, MemoryExtractor extractor, TimeProvider time)
{
    /// <summary>Every memory is sent with every request, so the list has to stay short.</summary>
    public const int MaxMemories = 50;

    private const int MaxLength = 200;

    private readonly SemaphoreSlim _writing = new(1, 1);

    /// <summary>Raised when memories change. May fire on any thread.</summary>
    public event Action? Changed;

    /// <summary>When off, nothing is learned and nothing remembered is sent to the model.</summary>
    public Task<bool> IsEnabledAsync() => store.IsEnabledAsync();

    public async Task SetEnabledAsync(bool enabled)
    {
        await store.SetEnabledAsync(enabled);
        Changed?.Invoke();
    }

    public Task<IReadOnlyList<Memory>> ListAsync() => store.ListAsync();

    /// <summary>The facts to give the model. Private ones are left out while it can search.</summary>
    public async Task<IReadOnlyList<string>> RecallAsync(bool canSearch) =>
        await IsEnabledAsync()
            ? (await store.ListAsync()).Where(m => !(canSearch && m.IsPrivate)).Select(m => m.Text).ToList()
            : [];

    /// <summary>
    /// Names the user has told Rookie, including private ones and while memory is off.
    /// Last names told on their own come back separately; first names told on their own are not needed.
    /// </summary>
    public async Task<(IReadOnlyList<string> FullNames, IReadOnlyList<string> LastNames)> KnownNamesAsync()
    {
        var facts = (await store.ListAsync())
            .Select(m => NameFact().Match(m.Text))
            .Where(match => match.Success)
            .ToLookup(
                match => match.Groups["kind"].Value.Trim().Equals("last", StringComparison.OrdinalIgnoreCase),
                match => match.Groups["name"].Value);
        return (facts[false].ToList(), facts[true].ToList());
    }

    /// <summary>Saves what a user's message says about them. Only pass text the user wrote.</summary>
    public async Task LearnAsync(string userMessage, bool isPrivate, Guid replyId, CancellationToken cancellationToken)
    {
        if (!await IsEnabledAsync())
        {
            return;
        }

        // The model is not told what is already known: a small model then invents new facts.
        // AddAsync drops the repeats instead.
        foreach (var fact in await extractor.ExtractAsync(userMessage, cancellationToken))
        {
            await AddAsync(fact, isPrivate, replyId);
        }
    }

    /// <summary>Returns false if the fact is blank, looks like a secret, is already known, or the list is full.</summary>
    public async Task<bool> AddAsync(string fact, bool isPrivate, Guid? sourceMessageId = null)
    {
        var text = fact.Trim();
        if (text.Length is 0 or > MaxLength || LooksSecret().IsMatch(text))
        {
            return false;
        }

        await _writing.WaitAsync();
        try
        {
            var memories = await store.ListAsync();
            var same = memories.FirstOrDefault(m => Normalize(m.Text) == Normalize(text));
            if (same is not null)
            {
                if (!same.IsPrivate || isPrivate)
                {
                    return false;
                }

                await store.SaveAsync(same with { IsPrivate = false });
            }
            else if (memories.Count >= MaxMemories)
            {
                return false;
            }
            else
            {
                await store.SaveAsync(new Memory(Guid.CreateVersion7(), text, isPrivate, time.GetUtcNow(), sourceMessageId));
            }
        }
        finally
        {
            _writing.Release();
        }

        Changed?.Invoke();
        return true;
    }

    public async Task RemoveAsync(Guid id)
    {
        await store.RemoveAsync(id);
        Changed?.Invoke();
    }

    public async Task ClearAsync()
    {
        foreach (var memory in await store.ListAsync())
        {
            await store.RemoveAsync(memory.Id);
        }

        Changed?.Invoke();
    }

    private static string Normalize(string text) => text.TrimEnd('.', ' ').ToUpperInvariant();

    /// <summary>The wording the extractor is asked to use for a name.</summary>
    [GeneratedRegex(@"^The user[’']s (?<kind>full |first |last )?name is (?<name>[^.,;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex NameFact();

    /// <summary>A backstop in case the model saves a secret despite being told not to.</summary>
    [GeneratedRegex(@"password|passcode|passphrase|api[ _-]?key|secret|token|\bPIN\b|social security|credit card",
        RegexOptions.IgnoreCase)]
    private static partial Regex LooksSecret();
}
