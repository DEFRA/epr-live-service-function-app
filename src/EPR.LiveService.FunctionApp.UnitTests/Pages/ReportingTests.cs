using EPR.LiveService.FunctionApp.Pages.Organisation;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class ReportingTests
{
    private const int ProducerId = 1;
    private const int ParentId = 2;

    [TestMethod]
    public async Task Run_ForAMemberWhoSwitchedScheme_ShouldShowTheCurrentOperatorAndTheHistory()
    {
        var html = await Run([], [Member(ProducerId, "New"), Member(ProducerId, "Old", ended: true, reason: "Example reason")]);

        html.Should().Contain("href=\"/api/organisations/100900\">New Operator</a>, which runs New Scheme.")
            .And.NotContain("Old Operator</a>, which runs")
            .And.Contain("<td>This organisation</td>")
            .And.Contain("<td class=\"date\">3 February 2026</td>")
            .And.Contain("Example reason: More details");
    }

    [TestMethod]
    public async Task Run_ForASubsidiary_ShouldShowItsParentsScheme() =>
        (await Run([Parent()], [Member(ParentId, "Group")])).Should()
            .Contain("Its parent, <a class=\"inline\" href=\"/api/organisations/100200\">Parent Ltd</a>, through")
            .And.Contain("Group Operator</a>, which runs Group Scheme.")
            .And.Contain("Parent: <a");

    [TestMethod]
    public async Task Run_WithAParentThatIsNotInAScheme_ShouldSaySo() =>
        (await Run([Parent()], [Member(ParentId, "Old", ended: true)])).Should()
            .Contain("The parent has no current compliance scheme.");

    [TestMethod]
    public async Task Run_WithNoSchemeParentOrPeople_ShouldNotSayItReportsForItself() =>
        (await Run([], [])).Should()
            .Contain("No current compliance scheme or parent is recorded.")
            .And.NotContain("it would be for itself");

    [TestMethod]
    public async Task Run_WithPeopleButNoSchemeOrParent_ShouldSayItWouldReportForItself() =>
        (await Run([], [], new PersonRow { Email = "jo@example.com" })).Should().Contain("it would be for itself");

    [TestMethod]
    public void Build_WithItsOwnSchemeAndAParentsScheme_ShouldShowBoth() =>
        ReportingViewModel.Build(ProducerId, [Parent()], [Member(ProducerId, "Own"), Member(ParentId, "Group")])
            .Now.Select(reporter => (reporter.Parent?.Name, reporter.Membership?.SchemeName))
            .Should().Equal((null, "Own Scheme"), ("Parent Ltd", "Group Scheme"));

    [TestMethod]
    public void Build_WithAPreviousParent_ShouldOnlyShowItInTheHistory()
    {
        var reporting = ReportingViewModel.Build(ProducerId, [Parent(ended: true)], [Member(ParentId, "Group")]);

        reporting.Now.Should().BeEmpty();
        reporting.Memberships.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Run_ForAnOperator_ShouldListItsSchemesAndLinkToTheMembers()
    {
        var scheme = new SchemeRow { ExternalId = Guid.NewGuid(), Name = "Example Scheme", CurrentMembers = 4 };
        var html = await Run([], [], isOperator: true, schemes: scheme);

        html.Should().Contain("Example Scheme")
            .And.Contain("<td>4</td>")
            .And.Contain($"/api/organisations/100123/members?scheme={scheme.ExternalId}")
            .And.NotContain("Who reports for this organisation");
    }

    private static async Task<string> Run(
        ParentRow[] parents, SchemeMembershipRow[] memberships, PersonRow? person = null,
        bool isOperator = false, params SchemeRow[] schemes)
    {
        var sql = new FakePageSql<OrganisationPage>()
            .Returns("organisation.sql", new OrganisationRow
            {
                Id = ProducerId, Name = "Example Ltd", ReferenceNumber = "100123", IsComplianceScheme = isOperator
            })
            .Returns("people.sql", person is null ? [] : new[] { person })
            .Returns("parents.sql", parents)
            .Returns("subsidiary_counts.sql", new SubsidiaryCountsRow())
            .Returns("scheme_memberships.sql", memberships)
            .Returns("schemes.sql", schemes);

        return (await new OrganisationPage(sql).Run(
            TestHttpRequestData.Get("/api/organisations/100123"), "100123")).ReadBodyAsString();
    }

    private static ParentRow Parent(bool ended = false) => new()
    {
        Id = ParentId,
        Name = "Parent Ltd",
        ReferenceNumber = "100200",
        RelationToDate = ended ? new DateTime(2026, 2, 3, 0, 0, 0, DateTimeKind.Utc) : null
    };

    private static SchemeMembershipRow Member(int id, string name, bool ended = false, string? reason = null) => new()
    {
        MemberId = id,
        MemberName = "Parent Ltd",
        MemberReferenceNumber = "100200",
        SchemeName = $"{name} Scheme",
        OperatorName = $"{name} Operator",
        OperatorReferenceNumber = "100900",
        JoinedOn = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
        EndedOn = ended ? new DateTimeOffset(2026, 2, 3, 0, 0, 0, TimeSpan.Zero) : null,
        RemovalReason = reason,
        RemovalDetails = reason is null ? null : "More details"
    };
}
