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
    private static readonly DateTime LeftOn = new(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc);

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
        var reporting = ReportingViewModel.Build(
            ProducerId, [Parent(ended: true)], [Member(ParentId, "Group", leftParentOn: LeftOn)]);

        reporting.Now.Should().BeEmpty();
        reporting.Memberships.Should().ContainSingle();
    }

    [TestMethod]
    public async Task Run_WithAPreviousParentStillInAScheme_ShouldEndTheRowWhenTheOrganisationLeft()
    {
        var html = await Run([Parent(ended: true)], [Member(ParentId, "Group", leftParentOn: LeftOn)]);

        html.Should().Contain("<td class=\"date\">15 January 2026<div>Left this parent</div></td>")
            .And.NotContain("<td class=\"date\">Current</td>")
            .And.NotContain("Not recorded");
    }

    [TestMethod]
    [DataRow(15, "15 January 2026", true)]
    [DataRow(40, "3 February 2026", false)]
    public void Build_WithAPreviousParentWhoseMembershipEnded_ShouldUseTheEarlierDate(
        int daysUntilLeaving, string to, bool endedByLeavingParent)
    {
        var leftOn = new DateTime(2025, 12, 31, 0, 0, 0, DateTimeKind.Utc).AddDays(daysUntilLeaving);

        var membership = ReportingViewModel.Build(
            ProducerId, [Parent(ended: true)], [Member(ParentId, "Group", ended: true, leftParentOn: leftOn)])
            .Memberships.Single();

        (membership.To, membership.EndedByLeavingParent).Should().Be((to, endedByLeavingParent));
    }

    [TestMethod]
    public async Task Run_WithAParentThatIsAlsoASubsidiary_ShouldSaySo() =>
        (await Run([Parent(isSubsidiary: true)], [])).Should().Contain("This parent is also a subsidiary.");

    [TestMethod]
    public async Task Run_WithDeletedRecords_ShouldTagThemInTheListAndTheHistory()
    {
        const string Tag = " <span class=\"tag\">Deleted</span>";
        var html = await Run([Parent(isDeleted: true)], [Member(ParentId, "Group", isDeleted: true)]);

        html.Should().Contain($"Parent Ltd</a>{Tag}, through")
            .And.Contain($"Group Operator</a>{Tag}, which runs Group Scheme{Tag}.")
            .And.Contain($"Parent Ltd</a>{Tag}</td>")
            .And.Contain($"<td>Group Scheme{Tag}</td>")
            .And.Contain($"Group Operator</a>{Tag}</td>");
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

    private static ParentRow Parent(
        bool ended = false, bool isDeleted = false, bool isSubsidiary = false) => new()
    {
        Id = ParentId,
        Name = "Parent Ltd",
        ReferenceNumber = "100200",
        IsDeleted = isDeleted,
        IsSubsidiary = isSubsidiary,
        RelationToDate = ended ? LeftOn : null
    };

    private static SchemeMembershipRow Member(
        int id, string name, bool ended = false, string? reason = null, DateTime? leftParentOn = null,
        bool isDeleted = false) => new()
    {
        MemberId = id,
        MemberName = "Parent Ltd",
        MemberReferenceNumber = "100200",
        MemberIsDeleted = isDeleted,
        SchemeName = $"{name} Scheme",
        SchemeIsDeleted = isDeleted,
        OperatorName = $"{name} Operator",
        OperatorReferenceNumber = "100900",
        OperatorIsDeleted = isDeleted,
        JoinedOn = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
        EndedOn = ended ? new DateTimeOffset(2026, 2, 3, 0, 0, 0, TimeSpan.Zero) : null,
        LeftParentOn = leftParentOn,
        RemovalReason = reason,
        RemovalDetails = reason is null ? null : "More details"
    };
}
