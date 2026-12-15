using System.Net;
using EPR.LiveService.FunctionApp.Pages.Organisation;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class OrganisationPageTests
{
    private static readonly OrganisationRow ExampleLtd = new()
    {
        Id = 1,
        Name = "Example Ltd",
        ReferenceNumber = "100123",
        CompaniesHouseNumber = "01234567",
        BuildingNumber = "1",
        Street = "Test Street",
        Postcode = "TE1 1ST"
    };

    [TestMethod]
    public async Task Run_WithAnUnknownReference_ShouldReturnNotFound()
    {
        var sql = new FakePageSql<OrganisationPage>().Returns<OrganisationRow>("organisation.sql");

        var response = await new OrganisationPage(sql).Run(
            TestHttpRequestData.Get("/api/organisations/999999"), "999999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [TestMethod]
    public async Task Run_WithTooManyPeople_ShouldSaySo()
    {
        var sql = new FakePageSql<OrganisationPage>()
            .Returns("organisation.sql", ExampleLtd)
            .HasTooManyRows("people.sql");

        var response = await new OrganisationPage(sql).Run(
            TestHttpRequestData.Get("/api/organisations/100123"), "100123");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.ReadBodyAsString().Should().Contain("Too much to show");
    }

    [TestMethod]
    public async Task Run_ShouldShowTheOrganisationAndHighlightThePerson()
    {
        var person = Person(1, role: null);
        var sql = new FakePageSql<OrganisationPage>()
            .Returns("organisation.sql", ExampleLtd)
            .Returns("people.sql", person)
            .Returns<ParentRow>("parents.sql")
            .Returns("subsidiary_counts.sql", new SubsidiaryCountsRow())
            .Returns<SchemeMembershipRow>("scheme_memberships.sql")
            .Returns<SchemeRow>("schemes.sql");

        var response = await new OrganisationPage(sql).Run(
            TestHttpRequestData.Get(
                "/api/organisations/100123",
                new Dictionary<string, string> { ["person"] = person.PersonExternalId.ToString() }),
            "100123");

        response.Headers.GetValues("Cache-Control").Should().Equal("no-store");
        response.ReadBodyAsString().Should()
            .Contain("1 Test Street, TE1 1ST")
            .And.Contain("company-information.service.gov.uk/company/01234567")
            .And.Contain("There is no current approved person.")
            .And.Contain($"id=\"person-{person.PersonExternalId}\" class=\"left highlighted\"")
            .And.Contain("<span class=\"tag\">Removed</span>");
    }

    [TestMethod]
    public async Task Run_WithAParentAndNoPeople_ShouldExplainWhyThereAreNoPeople()
    {
        var html = await RunWithNoPeople(new SubsidiaryCountsRow(), new ParentRow
        {
            Name = "Parent <Ltd>",
            ReferenceNumber = "100200",
            IsDeleted = true,
            RelationFromDate = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
        });

        html.Should().Contain("href=\"/api/organisations/100200\">Parent &lt;Ltd&gt;</a>")
            .And.Contain("<span class=\"tag\">Deleted</span>")
            .And.Contain("2 January 2026")
            .And.Contain("<td class=\"date\">Current</td>")
            .And.Contain("It is or was recorded as a subsidiary")
            .And.NotContain("There is no current approved person.");
    }

    [TestMethod]
    public async Task Run_WithOnlyAPreviousParentAndNoPeople_ShouldStillWarnAboutTheApprovedPerson() =>
        (await RunWithNoPeople(new SubsidiaryCountsRow(), new ParentRow
        {
            Name = "Parent Ltd",
            RelationToDate = new DateTime(2026, 2, 3, 0, 0, 0, DateTimeKind.Utc)
        })).Should()
            .Contain("There is no current approved person.")
            .And.Contain("It is or was recorded as a subsidiary");

    [TestMethod]
    public async Task Run_WithNoParentAndNoPeople_ShouldStillWarnAboutTheApprovedPerson() =>
        (await RunWithNoPeople(new SubsidiaryCountsRow())).Should()
            .Contain("No parent is recorded.")
            .And.Contain("No subsidiaries are recorded.")
            .And.Contain("There is no current approved person.")
            .And.Contain("No people are connected to this organisation.");

    [TestMethod]
    public async Task Run_WithSubsidiaries_ShouldCountAndLinkToThem() =>
        (await RunWithNoPeople(new SubsidiaryCountsRow { CurrentCount = 3, EndedCount = 2 })).Should()
            .Contain("3 current, 2 ended.")
            .And.Contain("href=\"/api/organisations/100123/subsidiaries\"");

    [TestMethod]
    public void Build_WithSeveralEnrolments_ShouldListThePersonOnce()
    {
        var model = Build(Person(1, role: 3), Person(1, role: 2, status: 7));

        model.People.Should().ContainSingle()
            .Which.Roles.Select(role => $"{role.Name} ({role.EnrolmentStatus})")
            .Should().Equal("Delegated person (Nominated)", "Basic user (Enrolled)");
    }

    [TestMethod]
    public void Build_ShouldOrderPeopleByRoleWithLeaversLast()
    {
        var model = Build(
            Person(1, role: null),
            Person(2, role: 3),
            Person(3, role: 3, personRole: 1),
            Person(4, role: 1, status: 3));

        model.People.Select(person => person.Roles.FirstOrDefault()?.Name)
            .Should().Equal("Approved person", "Admin user", "Basic user", null);
        model.HasApprovedPerson.Should().BeTrue();
    }

    [TestMethod]
    public void Build_WithAnApprovedPersonWhoHasNotAccepted_ShouldNotCountThem() =>
        Build(Person(1, role: 1, status: 5)).HasApprovedPerson.Should().BeFalse();

    [TestMethod]
    public void Build_ShouldLinkToTheInvitationOnlyForSomeoneWhoHasNotAccepted()
    {
        var model = Build(Person(1, role: 3, status: 5), Person(2, role: 3), Person(3, role: null));

        model.People.Select(person => person.InvitationLink).Should().BeEquivalentTo(
            ["/api/query/invitation_details#Email=person1%40example.com", null, null]);
    }

    [TestMethod]
    public void Build_WithAPersonRemovedByARegulator_ShouldShowTheirOldRole()
    {
        var person = Build(Person(1, role: 1, status: 3, removedByRegulator: true)).People.Single();

        person.StatusName.Should().Be("Removed by regulator");
        person.Roles.Single().Should().Be(new RoleViewModel("Approved person", "Approved", 1, HasEnded: true));
    }

    private static async Task<string> RunWithNoPeople(SubsidiaryCountsRow counts, params ParentRow[] parents)
    {
        var sql = new FakePageSql<OrganisationPage>()
            .Returns("organisation.sql", ExampleLtd)
            .Returns<PersonRow>("people.sql")
            .Returns("parents.sql", parents)
            .Returns("subsidiary_counts.sql", counts)
            .Returns<SchemeMembershipRow>("scheme_memberships.sql")
            .Returns<SchemeRow>("schemes.sql");

        var response = await new OrganisationPage(sql).Run(
            TestHttpRequestData.Get("/api/organisations/100123"), "100123");
        return response.ReadBodyAsString();
    }

    private static OrganisationViewModel Build(params PersonRow[] people) =>
        OrganisationViewModel.Build(
            ExampleLtd, people, new OrganisationRelationships([], new SubsidiaryCountsRow(), [], []), null);

    private static PersonRow Person(
        int id, int? role, int status = 1, int personRole = 2, bool removedByRegulator = false) => new()
    {
        ConnectionId = id,
        PersonRoleId = personRole,
        ConnectionIsDeleted = removedByRegulator,
        PersonExternalId = new Guid(id, 0, 0, new byte[8]),
        Email = $"person{id}@example.com",
        PersonIsDeleted = removedByRegulator,
        UserIsDeleted = false,
        EnrolmentId = role,
        ServiceRoleId = role,
        EnrolmentStatusId = role is null ? null : status,
        EnrolmentIsDeleted = role is null ? null : removedByRegulator
    };
}
