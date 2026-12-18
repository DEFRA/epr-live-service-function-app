using System.Net;
using EPR.LiveService.FunctionApp.Pages.Dashboard;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class DashboardPageTests
{
    private static readonly RegistrationWindowRow[] Windows =
    [
        Window("CsoLargeProducer", 2026, "2025-07-01", "2025-10-02"),
        Window("DirectLargeProducer", 2026, "2025-07-01", "2025-10-02"),
        Window("CsoSmallProducer", 2026, "2026-01-01", "2026-04-02"),
        Window("DirectSmallProducer", 2026, "2026-01-01", "2026-04-02"),
        Window("CsoLargeProducer", 2027, "2026-07-01", "2026-10-02"),
        Window("DirectLargeProducer", 2027, "2026-07-01", "2026-10-02"),
        Window("CsoSmallProducer", 2027, "2027-01-01", "2027-04-02"),
        Window("DirectSmallProducer", 2027, "2027-01-01", "2027-04-02")
    ];

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 28, 9, 0, 0, TimeSpan.Zero));

    [DataTestMethod]
    [DataRow("2026-06-30", 2026, "small")]
    [DataRow("2026-07-01", 2027, "large")]
    [DataRow("2026-12-31", 2027, "large")]
    [DataRow("2027-01-01", 2027, "small")]
    [DataRow("2025-01-01", 2026, "large")]
    public void Current_ShouldBeTheDeadlineWhoseWindowOpenedLast(string today, int year, string key)
    {
        var current = Deadline.Current(Deadline.FromWindows(Windows), Date(today))!;

        (current.Year, current.Key).Should().Be((year, key));
    }

    [TestMethod]
    public void FromWindows_ShouldShowTheLastDayAndThePackagingDueThen()
    {
        var deadlines = Deadline.FromWindows(Windows).Where(deadline => deadline.Year == 2027).ToArray();

        deadlines.Select(deadline => deadline.DateText).Should().Equal("1 October 2026", "1 April 2027");
        deadlines[0].PackagingPeriods.Select(period => (period.Code, period.Size)).Should().Equal(("2026-H1", "L"));
        deadlines[1].PackagingPeriods.Select(period => (period.Code, period.Size))
            .Should().Equal(("2026-H2", "L"), ("2026-P0", "S"));
    }

    [TestMethod]
    public void FromWindows_WhenSchemesAndDirectProducersHaveDifferentDeadlines_ShouldShowBoth() =>
        Deadline.FromWindows(
            [
                Window("CsoLargeProducer", 2028, "2027-07-01", "2027-10-09"),
                Window("DirectLargeProducer", 2028, "2027-07-01", "2027-10-02")
            ])
            .Should().ContainSingle().Which.DateText.Should().Be("1 October 2027 and 8 October 2027");

    [DataTestMethod]
    [DataRow("2025", null)]
    [DataRow("next", null)]
    [DataRow("2027", "medium")]
    public async Task Run_WithAnUnknownDeadline_ShouldReturnNotFound(string year, string? deadline) =>
        (await Run(Sql(), year, deadline)).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [TestMethod]
    public async Task Run_ShouldShowEachPanel()
    {
        var response = await Run(Sql());
        var body = response.ReadBodyAsString();

        response.Headers.GetValues("Cache-Control").Should().Equal("no-store");
        body.Should().Contain("2027 registration year")
            .And.Contain("1 October 2026 (in 3 days)")
            .And.Contain("Registration: large producers")
            .And.Contain("Of the 1,000 registered as large for 2026, this year:")
            .And.Contain("Packaging data: large producers, January to June 2026")
            .And.Contain("28 September 2026, 08:15")
            .And.NotContain("couldn't refresh");
    }

    [TestMethod]
    public async Task Run_ForTheSmallDeadline_ShouldCountBothSizesOfPackaging()
    {
        var sql = Sql();

        (await Run(sql, "2027", "small")).ReadBodyAsString()
            .Should().Contain("Registration: small producers")
            .And.Contain("Packaging data: large producers, July to December 2026")
            .And.Contain("Packaging data: small producers, January to December 2026");
        sql.Parameters["registration.sql"].Should().BeEquivalentTo(new { Year = 2027, Size = "S" });
    }

    [TestMethod]
    public async Task Run_AgainWithinFiveMinutes_ShouldRunNoQueries()
    {
        var sql = Sql();
        var page = Page(sql);
        await page.Run(Request(), null);
        sql.Parameters.Clear();

        _clock.Now = _clock.Now.AddMinutes(4);
        await page.Run(Request(), null);
        sql.Parameters.Should().BeEmpty();

        _clock.Now = _clock.Now.AddMinutes(1);
        await page.Run(Request(), null);
        sql.Parameters.Keys.Should().Equal("latest_load.sql");
    }

    [TestMethod]
    public async Task Run_AfterANewLoad_ShouldCountAgain()
    {
        var sql = Sql();
        var page = Page(sql);
        await page.Run(Request(), null);

        _clock.Now = _clock.Now.AddMinutes(5);
        sql.Returns("latest_load.sql", Load("2026-09-28T09:10:00Z"))
            .Returns("registration.sql", Registration(false, "Accepted", 4321));

        (await page.Run(Request(), null)).ReadBodyAsString().Should().Contain("4,321");
    }

    [TestMethod]
    public async Task Run_WhenARefreshFails_ShouldShowTheLastFiguresAndSaySo()
    {
        var sql = Sql();
        var page = Page(sql);
        await page.Run(Request(), null);

        _clock.Now = _clock.Now.AddMinutes(5);
        sql.Returns("latest_load.sql", Load("2026-09-28T09:10:00Z")).HasTooManyRows("registration.sql");

        (await page.Run(Request(), null)).ReadBodyAsString()
            .Should().Contain("Some figures are from 28 September 2026, 09:00.")
            .And.Contain("Of the 1,000 registered as large for 2026");
    }

    [TestMethod]
    public void Build_ShouldShowStatusesItDoesNotRecogniseAndHideEmptyOnes()
    {
        var panel = Build(
            Registration(true, "Accepted", 90),
            Registration(true, "On <hold>", 10)).Panels[0];

        panel.Statuses.Select(status => (status.Label, status.Count)).Should().Equal(
            ("Accepted", 90), ("Awaiting a decision", 0), ("Not in any submitted file", 0), ("Other: On <hold>", 10));
    }

    [TestMethod]
    public async Task Run_ShouldEscapeStatuses() =>
        (await Run(Sql().Returns("registration.sql", Registration(true, "On <hold>", 1)))).ReadBodyAsString()
            .Should().Contain("Other: On &lt;hold&gt;");

    [DataTestMethod]
    [DataRow(0, 1000, "")]
    [DataRow(1, 1000, "under 1%")]
    [DataRow(125, 1000, "13%")]
    [DataRow(999, 1000, "over 99%")]
    [DataRow(1000, 1000, "100%")]
    [DataRow(0, 0, "")]
    public void PercentText_ShouldNotRoundAFewProducersAway(int count, int total, string expected) =>
        new StatusCount("Accepted", count, total).PercentText.Should().Be(expected);

    private DashboardViewModel Build(params RegistrationCountRow[] registration)
    {
        var deadlines = Deadline.FromWindows(Windows);
        return DashboardViewModel.Build(
            deadlines[0],
            deadlines,
            new Cached<LatestLoadRow>(new LatestLoadRow(), _clock.Now, false),
            new Cached<DashboardCounts>(new DashboardCounts(registration, new RegistrationTimingRow(), [], [], [], []), _clock.Now, false),
            _clock.Now);
    }

    private Task<HttpResponseData> Run(FakePageSql<DashboardPage> sql, string? year = null, string? deadline = null) =>
        Page(sql).Run(Request(deadline), year);

    private DashboardPage Page(FakePageSql<DashboardPage> sql) =>
        new(sql, new DashboardCache(_clock, NullLogger<DashboardCache>.Instance), _clock);

    private static TestHttpRequestData Request(string? deadline = null) => TestHttpRequestData.Get(
        "/api/dashboard", deadline is null ? null : new Dictionary<string, string> { ["deadline"] = deadline });

    private static FakePageSql<DashboardPage> Sql() => new FakePageSql<DashboardPage>()
        .Returns("registration_windows.sql", Windows)
        .Returns("latest_load.sql", Load("2026-09-28T08:10:00Z"))
        .Returns(
            "registration.sql",
            Registration(false, "Accepted", 950), Registration(true, "Accepted", 900), Registration(true, "None", 100))
        .Returns("packaging.sql", new PackagingCountRow { Status = "Accepted", Producers = 940 })
        .Returns("registration_timing.sql", new RegistrationTimingRow { BeforeFinalWeek = 700 })
        .Returns("packaging_timing.sql", new PackagingTimingRow { BeforeFinalWeek = 600 })
        .Returns<SubmissionCountRow>("submissions.sql")
        .Returns<ResubmissionRow>("resubmissions.sql")
        .Returns<ActivityRow>("recent_activity.sql");

    private static LatestLoadRow Load(string loadedOn) => new()
    {
        EventsLoadedOn = DateTimeOffset.Parse(loadedOn),
        EventLoadFinishedOn = DateTimeOffset.Parse(loadedOn).AddMinutes(5)
    };

    private static RegistrationCountRow Registration(bool registeredLastYear, string status, int producers) =>
        new() { RegisteredLastYear = registeredLastYear, Status = status, Producers = producers };

    private static RegistrationWindowRow Window(string type, int year, string opens, string deadline) =>
        new() { WindowType = type, RegistrationYear = year, OpeningDate = Date(opens), DeadlineDate = Date(deadline), ClosingDate = Date($"{year + 1}-01-01") };

    private static DateTime Date(string value) =>
        DateTime.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
