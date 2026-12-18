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
    /// Either way, waits a minute before trying again, so a slow failure isn't repeated for everyone waiting.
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
            if (!isCurrent && !(now < slot.Failure?.RetryOn))
            {
                await RefreshAsync(slot, key, version, load);
            }

            return slot.Entry is { } result
                ? new Cached<T>((T)result.Value, result.RefreshedOn, slot.Failure is not null)
                : throw new InvalidOperationException(
                    $"Could not load {key} for the dashboard less than a minute ago.", slot.Failure?.Exception);
        }
        finally
        {
            slot.Gate.Release();
        }
    }

    private async Task RefreshAsync<T>(Slot slot, string key, string version, Func<Task<T>> load)
        where T : notnull
    {
        try
        {
            slot.Entry = new Entry(await load(), version, clock.GetUtcNow());
            slot.Failure = null;
        }
        catch (Exception exception)
        {
            slot.Failure = new Failure(exception, clock.GetUtcNow() + RetryDelay);
            if (slot.Entry is null)
            {
                throw;
            }

            logger.LogWarning(exception, "Could not refresh {Key}, so the dashboard is showing its last result.", key);
        }
    }

    private sealed record Entry(object Value, string Version, DateTimeOffset RefreshedOn);

    private sealed record Failure(Exception Exception, DateTimeOffset RetryOn);

    private sealed class Slot
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public Entry? Entry { get; set; }
        public Failure? Failure { get; set; }
    }
}
