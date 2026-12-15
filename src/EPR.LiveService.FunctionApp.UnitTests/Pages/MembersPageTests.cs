using System.Net;
using EPR.LiveService.FunctionApp.Pages.Members;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class MembersPageTests
{
    private static readonly OrganisationRow Operator = new() { Id = 1, Name = "Operator Ltd", ReferenceNumber = "100123" };

    [TestMethod]
    public async Task Run_WithAnUnknownReference_ShouldReturnNotFound() =>
        (await Run(new FakePageSql<MembersPage>().Returns<OrganisationRow>("organisation.sql")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

    [TestMethod]
    public async Task Run_ShouldListCurrentAndEndedMembers()
    {
        var response = await Run(Sql(Member("Current <Ltd>"), Member("Ended Ltd", ended: true)));

        response.Headers.GetValues("Cache-Control").Should().Equal("no-store");
        response.ReadBodyAsString().Should()
            .Contain("Current (1)")
            .And.Contain("Ended (1)")
            .And.Contain("href=\"/api/organisations/100200\">Current &lt;Ltd&gt;</a>")
            .And.Contain("3 February 2026")
            .And.Contain("Not recorded");
    }

    [TestMethod]
    public async Task Run_WithASchemeAndASearch_ShouldKeepBoth()
    {
        var scheme = Guid.NewGuid();
        var sql = Sql();

        var response = await Run(sql, new() { ["scheme"] = scheme.ToString(), ["q"] = " example " });

        sql.Parameters["members.sql"].Should().BeEquivalentTo(
            new { OrganisationId = 1, SchemeExternalId = (Guid?)scheme, Term = "example" });
        response.ReadBodyAsString().Should()
            .Contain($"name=\"scheme\" value=\"{scheme}\"")
            .And.Contain("Showing only one scheme and matches for \"example\".");
    }

    [TestMethod]
    public async Task Run_WithAnInvalidScheme_ShouldReturnBadRequest() =>
        (await Run(Sql(), new() { ["scheme"] = "nonsense" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [TestMethod]
    public async Task Run_WithTooManyMembers_ShouldOfferTheSearch()
    {
        var response = await Run(new FakePageSql<MembersPage>()
            .Returns("organisation.sql", Operator)
            .HasTooManyRows("members.sql"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.ReadBodyAsString().Should().Contain("Search for a member instead.").And.Contain("name=\"q\"");
    }

    private static Task<HttpResponseData> Run(
        FakePageSql<MembersPage> sql, Dictionary<string, string>? query = null) =>
        new MembersPage(sql).Run(TestHttpRequestData.Get("/api/organisations/100123/members", query), "100123");

    private static FakePageSql<MembersPage> Sql(params MemberRow[] members) =>
        new FakePageSql<MembersPage>().Returns("organisation.sql", Operator).Returns("members.sql", members);

    private static MemberRow Member(string name, bool ended = false) => new()
    {
        Name = name,
        ReferenceNumber = "100200",
        SchemeName = "Example Scheme",
        JoinedOn = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
        EndedOn = ended ? new DateTimeOffset(2026, 2, 3, 0, 0, 0, TimeSpan.Zero) : null
    };
}
