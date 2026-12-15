using System.Net;
using EPR.LiveService.FunctionApp.Pages.Subsidiaries;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class SubsidiariesPageTests
{
    private const int UserId = 7;
    private static readonly Guid SignInId = Guid.NewGuid();
    private static readonly OrganisationRow Parent = new() { Id = 1, Name = "Parent Ltd", ReferenceNumber = "100123" };

    [TestMethod]
    public async Task Run_WithAnUnknownReference_ShouldReturnNotFound()
    {
        var sql = new FakePageSql<SubsidiariesPage>().Returns<OrganisationRow>("organisation.sql");

        (await Run(sql)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Run_ShouldListCurrentAndEndedSubsidiaries()
    {
        var sql = Sql(
            Subsidiary("Current <Ltd>"),
            Subsidiary("Ended Ltd", ended: true, reason: "Example reason"));

        var response = await Run(sql);

        response.Headers.GetValues("Cache-Control").Should().Equal("no-store");
        response.ReadBodyAsString().Should()
            .Contain("Current (1)")
            .And.Contain("Ended (1)")
            .And.Contain("href=\"/api/organisations/100200\">Current &lt;Ltd&gt;</a>")
            .And.Contain("3 February 2026")
            .And.Contain("Example reason");
    }

    [TestMethod]
    public async Task Run_WithTooManySubsidiaries_ShouldOfferTheSearch()
    {
        var sql = new FakePageSql<SubsidiariesPage>()
            .Returns("organisation.sql", Parent)
            .HasTooManyRows("subsidiaries.sql");

        var response = await Run(sql);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.ReadBodyAsString().Should()
            .Contain("Search for a subsidiary instead.")
            .And.Contain("name=\"q\"")
            .And.NotContain("Current (");
    }

    [TestMethod]
    public async Task Run_WithASearch_ShouldTrimItAndOfferToShowAll()
    {
        var sql = Sql();

        var response = await Run(sql, " example ");

        sql.Parameters["subsidiaries.sql"].Should().BeEquivalentTo(new { OrganisationId = 1, Term = "example" });
        response.ReadBodyAsString().Should().Contain("Showing only matches for \"example\".").And.Contain("Show all");
    }

    [TestMethod]
    public async Task Run_WithABlankSearch_ShouldShowEverything()
    {
        var sql = Sql();

        await Run(sql, " ");

        sql.Parameters["subsidiaries.sql"].Should().BeEquivalentTo(new { OrganisationId = 1, Term = (string?)null });
    }

    [TestMethod]
    public async Task Run_ShouldLookUpOnlyTheUsersItShows()
    {
        var sql = Sql(
            Subsidiary("A", addedBy: SignInId),
            Subsidiary("B", addedBy: SignInId),
            Subsidiary("C", addedBy: Guid.Empty),
            Subsidiary("D", ended: true));

        await Run(sql);

        sql.Parameters["users.sql"].Should().BeEquivalentTo(new { SignInIds = new[] { SignInId }, UserIds = new[] { UserId } });
    }

    [TestMethod]
    public void Build_ShouldSayWhoAddedTheSubsidiaryAndWhereTheyWork() =>
        Build(Subsidiary("A", addedBy: SignInId), User("Scheme Ltd", isOperator: true), User("Other Ltd"), User("Other Ltd"))
            .AddedBy.Should().Be("Jo Example (Scheme Ltd, a compliance scheme operator; Other Ltd)");

    [TestMethod]
    public void Build_WithOrganisationsTheyLeft_ShouldLabelThemAndListThemLast() =>
        Build(
            Subsidiary("A", addedBy: SignInId),
            User("Old Scheme Ltd", isOperator: true, isPast: true),
            User("Rejoined Ltd", isPast: true),
            User("Rejoined Ltd"))
            .AddedBy.Should().Be("Jo Example (Rejoined Ltd; Old Scheme Ltd, a compliance scheme operator (past))");

    [TestMethod]
    public void Build_WithNoAuditRow_ShouldNotGuessWhoAddedIt()
    {
        var subsidiary = Build(Subsidiary("A", ended: true), User("Parent Ltd"));

        subsidiary.AddedBy.Should().Be("Not recorded");
        subsidiary.LastChangedBy.Should().Be("Jo Example (Parent Ltd)");
        subsidiary.EndReason.Should().Be("Not recorded");
    }

    [TestMethod]
    public void Build_WithAnUnknownUser_ShouldShowTheirId() =>
        Build(Subsidiary("A", addedBy: SignInId)).AddedBy.Should().Be($"Unknown user, sign-in ID {SignInId}");

    private static SubsidiaryViewModel Build(SubsidiaryRow row, params UserRow[] users) =>
        SubsidiaryViewModel.Build(row, users);

    private static Task<HttpResponseData> Run(FakePageSql<SubsidiariesPage> sql, string? search = null) =>
        new SubsidiariesPage(sql).Run(
            TestHttpRequestData.Get(
                "/api/organisations/100123/subsidiaries",
                search is null ? null : new Dictionary<string, string> { ["q"] = search }),
            "100123");

    private static FakePageSql<SubsidiariesPage> Sql(params SubsidiaryRow[] subsidiaries) =>
        new FakePageSql<SubsidiariesPage>()
            .Returns("organisation.sql", Parent)
            .Returns("subsidiaries.sql", subsidiaries)
            .Returns("users.sql", User("Parent Ltd"));

    private static SubsidiaryRow Subsidiary(
        string name, bool ended = false, Guid? addedBy = null, string? reason = null) => new()
    {
        Name = name,
        ReferenceNumber = "100200",
        RelationFromDate = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc),
        RelationToDate = ended ? new DateTime(2026, 2, 3, 0, 0, 0, DateTimeKind.Utc) : null,
        RelationExpiryReason = reason,
        AddedBySignInId = addedBy,
        LastChangedByUserId = UserId
    };

    private static UserRow User(string organisation, bool isOperator = false, bool isPast = false) => new()
    {
        UserId = UserId,
        SignInId = SignInId,
        FirstName = "Jo",
        LastName = "Example",
        Email = "jo@example.com",
        OrganisationName = organisation,
        IsOperator = isOperator,
        IsPast = isPast
    };
}
