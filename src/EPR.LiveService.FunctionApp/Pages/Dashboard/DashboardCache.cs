using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed record Cached<T>(T Value, DateTimeOffset RefreshedOn, bool RefreshFailed);

/// <summary>
/// Keeps results in memory for everyone, because the dashboard's queries are slow and Synapse
/// only loads about hourly. Nothing is refreshed until someone asks for it.
/// </summary>
public sealed class DashboardCache(TimeProvider clock, ILogger<DashboardCache> logger)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Slot> _slots = new();

    /// <summary>
    /// Runs <paramref name="load"/> if there is no result, it is too old, or the version has changed.
    /// If that fails, returns the last result marked as failed, or throws if there isn't one.
    /// </summary>
    public async Task<Cached<T>> GetAsync<T>(string key, string version, TimeSpan maxAge, Func<Task<T>> load)
        where T : notnull
    {
        var slot = _slots.GetOrAdd(key, _ => new Slot());

        // People who arrive during a refresh wait here, then use its result.
        await slot.Gate.WaitAsync();
        try
        {
            var now = clock.GetUtcNow();
            var entry = slot.Entry;
            var isCurrent = entry is not null && entry.Version == version && now - entry.RefreshedOn < maxAge;
            if (!isCurrent && !(now < entry?.RetryOn))
            {
                slot.Entry = entry = await RefreshAsync(key, version, entry, load);
            }

            return new Cached<T>((T)entry!.Value, entry.RefreshedOn, entry.RetryOn is not null);
        }
        finally
        {
            slot.Gate.Release();
        }
    }

    private async Task<Entry> RefreshAsync<T>(string key, string version, Entry? previous, Func<Task<T>> load)
        where T : notnull
    {
        try
        {
            return new Entry(await load(), version, clock.GetUtcNow(), null);
        }
        catch (Exception exception) when (previous is not null)
        {
            logger.LogWarning(exception, "Could not refresh {Key}, so the dashboard is showing its last result.", key);
            return previous with { RetryOn = clock.GetUtcNow() + RetryDelay };
        }
    }

    private sealed record Entry(object Value, string Version, DateTimeOffset RefreshedOn, DateTimeOffset? RetryOn);

    private sealed class Slot
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public Entry? Entry { get; set; }
    }
}
