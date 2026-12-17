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
public class DashboardListTests
{
    private const string MissingRegistration = "/api/dashboard/2027?deadline=large&list=not-registered";

    [TestMethod]
    public async Task List_ShouldGroupOrganisationsAndRunNoPanelQueries()
    {
        var sql = Sql().Returns(
            "missing_registration.sql",
            Missing("Direct", "100001", "Alpha"),
            Missing("Same scheme", "100002", "Beta & <Co>"),
            Missing("Mystery", "100003", "Gamma"));

        var body = (await Run(sql, TestHttpRequestData.Get(Path(), Query("large", "not-registered")))).ReadBodyAsString();

        body.Should().Contain("Registered as large for 2026, not in any 2027 registration file")
            .And.Contain("3 organisations.")
            .And.Contain("2026 registration sent by")
            .And.Contain("Beta &amp; &lt;Co&gt;")
            .And.Contain("href=\"/api/organisations/100001\"");
        body.IndexOf("Still in the scheme", StringComparison.Ordinal)
            .Should().BeLessThan(body.IndexOf("Registered directly (1)", StringComparison.Ordinal));
        body.IndexOf("Registered directly (1)", StringComparison.Ordinal)
            .Should().BeLessThan(body.IndexOf("Other: Mystery (1)", StringComparison.Ordinal));
        sql.Parameters.Keys.Should().BeEquivalentTo(
            "registration_windows.sql", "latest_load.sql", "schemes.sql", "missing_registration.sql");
        sql.Parameters["missing_registration.sql"].Should().BeEquivalentTo(
            new { Year = 2027, Size = "L", Scheme = (string?)null, Term = (string?)null });
    }

    [DataTestMethod]
    [DataRow("large", "packaging-large", "2026-H1", "L")]
    [DataRow("small", "packaging-large", "2026-H2", "L")]
    [DataRow("small", "packaging-small", "2026-P0", "S")]
    public async Task PackagingList_ShouldUseThePeriodDueByTheDeadline(string deadline, string list, string period, string size)
    {
        var sql = Sql().Returns(
            "missing_packaging.sql",
            new MissingPackagingRow { GroupName = "Awaiting", ReferenceNumber = "100001", RegistrationSentBy = "Scheme A" });

        (await Run(sql, TestHttpRequestData.Get(Path(), Query(deadline, list)))).ReadBodyAsString()
            .Should().Contain("Awaiting a decision (1)").And.Contain("Organisation not found").And.Contain("1 organisation.");
        sql.Parameters["missing_packaging.sql"].Should().BeEquivalentTo(
            new { Year = 2027, Size = size, PackagingPeriod = period, Scheme = (string?)null, Term = (string?)null });
    }

    [TestMethod]
    public async Task NeverRegisteredList_ShouldNotShowWhoSentARegistration()
    {
        var sql = Sql().Returns(
            "never_registered.sql",
            new NeverRegisteredRow { GroupName = "Member never in a file", ReferenceNumber = "100001", Name = "Alpha", CurrentScheme = "Scheme A" });

        (await Run(sql, TestHttpRequestData.Get(Path(), Query("large", "no-registration")))).ReadBodyAsString()
            .Should().Contain("In a scheme, and never in a submitted file (1)").And.NotContain("registration sent by");
    }

    [TestMethod]
    public async Task Search_ShouldPassTheSchemeAndTermAndKeepThemInTheForm()
    {
        var sql = Sql().Returns<MissingRegistrationRow>("missing_registration.sql");

        var body = (await Run(sql, TestHttpRequestData.PostForm("/api/dashboard/2027", "scheme=scheme-b&q=+Box+%26+Co+"),
            list: "not-registered")).ReadBodyAsString();

        sql.Parameters["missing_registration.sql"].Should().BeEquivalentTo(
            new { Year = 2027, Size = "L", Scheme = "scheme-b", Term = "Box & Co" });
        body.Should().Contain("<option value=\"scheme-b\" selected>Scheme B</option>")
            .And.Contain("value=\"Box &amp; Co\"")
            .And.Contain("0 organisations in Scheme B matching \"Box &amp; Co\".")
            .And.Contain($"action=\"{MissingRegistration.Replace("&", "&amp;")}\"");
    }

    [DataTestMethod]
    [DataRow(null, "any", "0 organisations in a scheme.")]
    [DataRow("scheme=", null, "0 organisations.")]
    [DataRow("scheme=none", "none", "0 organisations not in a scheme.")]
    public async Task NeverRegisteredList_ShouldOpenOnSchemeMembers(string? form, string? scheme, string expected)
    {
        var sql = Sql().Returns<NeverRegisteredRow>("never_registered.sql");
        var request = form is null
            ? TestHttpRequestData.Get(Path())
            : TestHttpRequestData.PostForm(Path(), form);

        var body = (await Run(sql, request, "no-registration")).ReadBodyAsString();

        sql.Parameters["never_registered.sql"].Should().BeEquivalentTo(
            new { Year = 2027, Scheme = scheme, Term = (string?)null });
        body.Should().Contain(expected);
        body.Contains("Clear the search").Should().Be(form is not null);
    }

    [TestMethod]
    public async Task Search_WithAnUnknownScheme_ShouldBeRejected()
    {
        var sql = Sql();

        (await Run(sql, TestHttpRequestData.PostForm("/api/dashboard/2027", "scheme=elsewhere"), list: "not-registered"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        sql.Parameters.Keys.Should().NotContain("missing_registration.sql");
    }

    [TestMethod]
    public async Task List_WithTooManyRows_ShouldAskForANarrowerSearch()
    {
        var response = await Run(
            Sql().HasTooManyRows("never_registered.sql"),
            TestHttpRequestData.Get(Path(), Query("large", "no-registration")));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.ReadBodyAsString().Should().Contain("Choose a scheme or search for an organisation.")
            .And.Contain("<form class=\"search-form\"");
    }

    [DataTestMethod]
    [DataRow("unknown")]
    [DataRow("packaging-small")]
    public async Task List_NotForThisDeadline_ShouldReturnNotFound(string list) =>
        (await Run(Sql(), TestHttpRequestData.Get(Path(), Query("large", list))))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

    [DataTestMethod]
    [DataRow("Submitted", null, true, "File submitted")]
    [DataRow("RegistrationApplicationSubmitted", null, false, "Application submitted")]
    [DataRow("RegulatorRegistrationDecision", "Accepted", false, "Decision: Granted")]
    [DataRow("RegulatorRegistrationDecision", "Accepted", true, "Decision: Accepted")]
    [DataRow("RegulatorRegistrationDecision", "Rejected", false, "Decision: Refused")]
    [DataRow("RegulatorRegistrationDecision", "Queried", false, "Decision: Queried")]
    [DataRow("RegulatorPoMDecision", "Rejected", true, "Decision: Rejected")]
    [DataRow("RegulatorPoMDecision", null, true, "Decision: none given")]
    [DataRow("SomethingNew", null, false, "Other: SomethingNew")]
    public void Activity_ShouldSayWhatHappened(string type, string? decision, bool hasFileId, string expected) =>
        new ActivityRow { Type = type, Decision = decision, HasFileId = hasFileId }.EventText.Should().Be(expected);

    [TestMethod]
    public void Activity_ShouldNameTheSchemeAndLinkToTheSender()
    {
        var row = new ActivityRow
        {
            SubmissionType = "Producer", SenderReferenceNumber = "100001", SenderName = "Operator", SchemeName = "Scheme A"
        };

        (row.SubmissionText, row.SenderText, row.SenderLink)
            .Should().Be(("Packaging data", "Scheme A", "/api/organisations/100001"));
    }

    private static string Path() => "/api/dashboard/2027";

    private static Dictionary<string, string> Query(string deadline, string list) =>
        new() { ["deadline"] = deadline, ["list"] = list };

    private static Task<HttpResponseData> Run(
        FakePageSql<DashboardPage> sql, HttpRequestData request, string? list = null)
    {
        if (list is not null)
        {
            request.Query["deadline"] = "large";
            request.Query["list"] = list;
        }

        var clock = new FakeClock(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
        return new DashboardPage(sql, new DashboardCache(clock, NullLogger<DashboardCache>.Instance), clock)
            .Run(request, "2027");
    }

    private static FakePageSql<DashboardPage> Sql() => new FakePageSql<DashboardPage>()
        .Returns("registration_windows.sql", Window("DirectLargeProducer", 2026, 10), Window("DirectSmallProducer", 2027, 4))
        .Returns("latest_load.sql", new LatestLoadRow())
        .Returns(
            "schemes.sql",
            new SchemeRow { ExternalId = "scheme-a", Name = "Scheme A" },
            new SchemeRow { ExternalId = "scheme-b", Name = "Scheme B" });

    private static MissingRegistrationRow Missing(string group, string reference, string name) =>
        new() { GroupName = group, ReferenceNumber = reference, Name = name, RegistrationSentBy = "Scheme A" };

    private static RegistrationWindowRow Window(string type, int deadlineYear, int deadlineMonth) => new()
    {
        WindowType = type,
        RegistrationYear = 2027,
        OpeningDate = new DateTime(2026, 7, 1),
        DeadlineDate = new DateTime(deadlineYear, deadlineMonth, 2),
        ClosingDate = new DateTime(2028, 1, 1)
    };
}
