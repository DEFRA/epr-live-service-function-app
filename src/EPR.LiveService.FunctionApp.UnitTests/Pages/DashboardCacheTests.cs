using EPR.LiveService.FunctionApp.Pages.Dashboard;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class DashboardCacheTests
{
    private static readonly DateTimeOffset Start = new(2026, 9, 28, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeClock _clock = new(Start);
    private readonly DashboardCache _cache;
    private int _runs;

    public DashboardCacheTests() => _cache = new DashboardCache(_clock, NullLogger<DashboardCache>.Instance);

    [TestMethod]
    public async Task GetAsync_WithinTheMaximumAge_ShouldNotRunAgain()
    {
        await Get();
        _clock.Now = Start.AddMinutes(59);

        (await Get()).Should().Be(new Cached<string>("run 1", Start, false));
    }

    [TestMethod]
    public async Task GetAsync_AtTheMaximumAge_ShouldRunAgain()
    {
        await Get();
        _clock.Now = Start.AddHours(1);

        (await Get()).Value.Should().Be("run 2");
    }

    [TestMethod]
    public async Task GetAsync_WithANewVersion_ShouldRunAgain()
    {
        await Get("load 1");

        (await Get("load 2")).Value.Should().Be("run 2");
    }

    [TestMethod]
    public async Task GetAsync_ForSeveralPeopleAtOnce_ShouldRunOnce()
    {
        var finish = new TaskCompletionSource<string>();
        Task<string> Load()
        {
            _runs++;
            return finish.Task;
        }

        var requests = Enumerable.Range(0, 5)
            .Select(_ => _cache.GetAsync("key", "load 1", TimeSpan.FromHours(1), Load))
            .ToArray();
        finish.SetResult("done");

        (await Task.WhenAll(requests)).Should().OnlyContain(result => result.Value == "done");
        _runs.Should().Be(1);
    }

    [TestMethod]
    public async Task GetAsync_WhenARefreshFails_ShouldKeepTheLastResultAndRetryAfterAMinute()
    {
        await Get("load 1");
        _clock.Now = Start.AddMinutes(10);

        (await _cache.GetAsync<string>("key", "load 2", TimeSpan.FromHours(1), () => throw new TimeoutException()))
            .Should().Be(new Cached<string>("run 1", Start, true));
        (await Get("load 2")).Should().Be(new Cached<string>("run 1", Start, true));

        _clock.Now = Start.AddMinutes(11);
        (await Get("load 2")).Should().Be(new Cached<string>("run 2", _clock.Now, false));
    }

    [TestMethod]
    public async Task GetAsync_WhenTheFirstRunFails_ShouldNotRunAgainForAMinute()
    {
        var first = () => _cache.GetAsync<string>("key", "load 1", TimeSpan.FromHours(1), () => throw new TimeoutException());
        var next = () => Get();

        await first.Should().ThrowAsync<TimeoutException>();
        await next.Should().ThrowAsync<InvalidOperationException>();
        _runs.Should().Be(0);

        _clock.Now = Start.AddMinutes(1);
        (await Get()).Should().Be(new Cached<string>("run 1", _clock.Now, false));
    }

    private Task<Cached<string>> Get(string version = "load 1") =>
        _cache.GetAsync("key", version, TimeSpan.FromHours(1), () => Task.FromResult($"run {++_runs}"));
}
