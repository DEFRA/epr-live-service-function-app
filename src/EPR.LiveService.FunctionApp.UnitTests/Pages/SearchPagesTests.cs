using System.Net;
using EPR.LiveService.FunctionApp.Pages.FindOrganisation;
using EPR.LiveService.FunctionApp.Pages.FindUser;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class SearchPagesTests
{
    private static readonly Guid PersonId = Guid.NewGuid();

    [TestMethod]
    public async Task FindOrganisation_WithOneMatch_ShouldOpenIt()
    {
        var response = await FindOrganisation("100123", Organisation("Example Ltd", "100123"));

        response.StatusCode.Should().Be(HttpStatusCode.SeeOther);
        Location(response).Should().Be("/api/organisations/100123");
    }

    [TestMethod]
    public async Task FindOrganisation_WithSeveralMatches_ShouldListAndLabelThem()
    {
        var html = (await FindOrganisation(
            "ltd",
            Organisation("Example <Ltd>", "100123"),
            Organisation("Old Ltd", "100124", isDeleted: true))).ReadBodyAsString();

        html.Should().Contain("2 organisations found.")
            .And.Contain("href=\"/api/organisations/100123\"")
            .And.Contain("Example &lt;Ltd&gt;")
            .And.Contain("<span class=\"tag\">Deleted</span>");
    }

    [TestMethod]
    public async Task FindOrganisation_WithNoReferenceNumber_ShouldListItWithoutALink()
    {
        var response = await FindOrganisation("ltd", Organisation("Example Ltd", null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.ReadBodyAsString().Should().Contain("Example Ltd").And.NotContain("/api/organisations/");
    }

    [TestMethod]
    public async Task FindOrganisation_WithNoMatches_ShouldSaySo() =>
        (await FindOrganisation("<zzz>")).ReadBodyAsString()
            .Should().Contain("No organisations match \"&lt;zzz&gt;\".");

    [TestMethod]
    public async Task FindOrganisation_WithTooManyMatches_ShouldAskForANarrowerSearch()
    {
        var matches = Enumerable.Range(0, FindOrganisationPage.MaxResults + 1)
            .Select(i => Organisation($"Company {i}", $"{100000 + i}"))
            .ToArray();

        var html = (await FindOrganisation("company", matches)).ReadBodyAsString();

        html.Should().Contain("More than 50 organisations match.").And.NotContain("Company 1");
    }

    [TestMethod]
    public async Task FindOrganisation_WithNothingEntered_ShouldReturnBadRequest() =>
        (await FindOrganisation("  ")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [TestMethod]
    public async Task FindUser_WithOneMatch_ShouldOpenTheirOrganisationWithThemHighlighted()
    {
        var response = await FindUser("q=jo%40example.com", Person("jo@example.com", enrolments: 0));

        response.StatusCode.Should().Be(HttpStatusCode.SeeOther);
        Location(response).Should().Be($"/api/organisations/100123?person={PersonId}#person-{PersonId}");
    }

    [TestMethod]
    public async Task FindUser_ShouldDecodeTheFormAndTrimTheSearch()
    {
        var sql = new FakePageSql<FindUserPage>().Returns<PersonMatch>("people.sql");

        await new FindUserPage(sql).Run(TestHttpRequestData.PostForm("/api/find-user", "q=+jo%2Btest%40example.com+"));

        sql.Parameters["people.sql"].Should().BeEquivalentTo(new { Term = "jo+test@example.com", MaxResults = 50 });
    }

    [TestMethod]
    public async Task FindUser_WithSeveralMatches_ShouldListTheirStatuses()
    {
        var html = (await FindUser(
            "q=jo",
            Person("jo@example.com", enrolments: 1),
            Person("jo@example.com", enrolments: 0))).ReadBodyAsString();

        html.Should().Contain("2 people found.")
            .And.Contain("<span class=\"tag\">Active</span>")
            .And.Contain("<span class=\"tag\">Removed</span>");
    }

    [TestMethod]
    public async Task FindUser_WithNoMatches_ShouldSaySo() =>
        (await FindUser("q=nobody")).ReadBodyAsString().Should().Contain("No people match \"nobody\".");

    [TestMethod]
    public async Task FindUser_WithTooManyMatches_ShouldAskForANarrowerSearch() =>
        (await FindUser("q=jo", Enumerable.Repeat(Person("jo@example.com", 1), FindUserPage.MaxResults + 1).ToArray()))
            .ReadBodyAsString().Should().Contain("More than 50 people match.").And.NotContain("jo@example.com");

    [TestMethod]
    public async Task FindUser_ShouldLetTheBrowserSendItsOriginWhenSearchingAgain()
    {
        var response = await FindUser("q=nobody");

        response.ReadBodyAsString().Should().Contain("method=\"post\" action=\"/api/find-user\"");
        response.Headers.GetValues("Referrer-Policy").Should().Equal("same-origin");
        response.Headers.GetValues("Cache-Control").Should().Equal("no-store");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("q=")]
    public async Task FindUser_WithNothingEntered_ShouldReturnBadRequest(string form) =>
        (await FindUser(form)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    private static Task<HttpResponseData> FindOrganisation(string term, params OrganisationMatch[] matches) =>
        new FindOrganisationPage(new FakePageSql<FindOrganisationPage>().Returns("organisations.sql", matches))
            .Run(TestHttpRequestData.Get("/api/find-organisation", new Dictionary<string, string> { ["q"] = term }));

    private static Task<HttpResponseData> FindUser(string form, params PersonMatch[] matches) =>
        new FindUserPage(new FakePageSql<FindUserPage>().Returns("people.sql", matches))
            .Run(TestHttpRequestData.PostForm("/api/find-user", form));

    private static string Location(HttpResponseData response) => response.Headers.GetValues("Location").Single();

    private static OrganisationMatch Organisation(string name, string? reference, bool isDeleted = false) =>
        new() { ExternalId = Guid.NewGuid(), Name = name, ReferenceNumber = reference, IsDeleted = isDeleted };

    private static PersonMatch Person(string email, int enrolments) => new()
    {
        ExternalId = PersonId,
        Email = email,
        OrganisationName = "Example Ltd",
        ReferenceNumber = "100123",
        UserIsDeleted = false,
        EnrolmentCount = enrolments,
        LiveEnrolmentCount = enrolments
    };
}
