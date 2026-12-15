using System.Net;
using System.Text.Json;
using EPR.LiveService.FunctionApp.Pages.Timeline;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

/// <summary>
/// The audit rows copy the shapes that the accounts service saves. Person, user,
/// connection and enrolment share an ID here to keep the tests short.
/// </summary>
[TestClass]
public class TimelineTests
{
    private const int Sam = 1;
    private const int Jo = 2;
    private const int Alex = 3;

    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 9, 30, 0, TimeSpan.Zero);
    private static readonly OrganisationRow ExampleLtd = new() { Id = 1, Name = "Example Ltd", ReferenceNumber = "100123" };
    private static readonly OrganisationRow DeletedLtd = new()
    {
        Id = 1, Name = "Deleted Ltd", ReferenceNumber = "100123", IsDeleted = true, LastUpdatedOn = Now
    };

    [TestMethod]
    public void CreatedAccount_ShouldNameThePerson() =>
        Titles(
            Added("Organisation", 1),
            Added("Person", Sam), Added("User", Sam), Added("PersonOrganisationConnection", Sam),
            Enrolment("Added", Sam, null, null, 1, 2))
            .Should().Equal("Sam Smith created the organisation's account");

    [TestMethod]
    public void Invite_ShouldSayWhoAndWhichRole()
    {
        var entry = Entries(
            Added("Person", Jo), Added("User", Jo), Added("PersonOrganisationConnection", Jo),
            Enrolment("Added", Jo, null, null, 3, 5)).Single();

        entry.Title.Should().Be("Jo Jones was invited as basic user");
        entry.Actor.Should().Be("Ash Actor (Example Ltd)");
    }

    [TestMethod]
    public void InvitedAgain_ShouldBeRecognised() =>
        Titles(Modified("User", Jo, new { InviteToken = (string?)null }, new { InviteToken = "secret" }),
            Enrolment("Added", Jo, null, null, 3, 5))
            .Should().Equal("Jo Jones was invited again as basic user");

    [TestMethod]
    public void AcceptedInvitation_ShouldBeRecognised() =>
        Titles(Enrolment("Modified", Jo, 3, 5, 3, 1)).Should().Equal("Jo Jones accepted an invitation as basic user");

    [TestMethod]
    public void AcceptedInvitationAsApprovedPerson_ShouldAppearWithNoOrganisationOrActingUser()
    {
        var entry = Entries(
            Anonymous(Added("ApprovedPersonEnrolment", 9, new { EnrolmentId = Alex })),
            Anonymous(Enrolment("Modified", Alex, 1, 5, 1, 2))).Single();

        entry.Title.Should().Be("Alex Ash accepted an invitation as approved person");
        entry.Actor.Should().Be("Not recorded");
    }

    [TestMethod]
    public void Removal_ShouldNameThePersonWhoseEnrolmentIsGone()
    {
        var entry = Entries(Enrolment("Deleted", Jo, 3, 1, null, null)).Single();

        entry.Title.Should().Be("Jo Jones was removed");
        entry.Details.Should().Equal("Jo Jones was basic user (Enrolled)");
        entry.RemovedPersonIds.Should().Equal(Jo);
    }

    [TestMethod]
    public void RegulatorReplacement_ShouldBeOneEntryCoveringEveryoneAffected()
    {
        var entry = Entries(
            SoftDeleted("Person", Sam), SoftDeleted("PersonOrganisationConnection", Sam), SoftDeleted("Enrolment", Sam),
            Enrolment("Modified", Jo, 2, 3, 3, 3),
            Added("Person", Alex), Enrolment("Added", Alex, null, null, 1, 5)).Single();

        entry.Title.Should().Be("Sam Smith was removed as approved person");
        entry.Details.Should().Equal(
            "Alex Ash was invited to replace them",
            "Jo Jones changed from delegated person to basic user");
        entry.RemovedPersonIds.Should().Equal(Sam);
    }

    [TestMethod]
    public void RegulatorPromotion_ShouldSayWhoWasNominated() =>
        Entries(SoftDeleted("Person", Sam), Enrolment("Added", Jo, null, null, 1, 7)).Single()
            .Details.Should().Equal("Jo Jones was nominated to replace them");

    [TestMethod]
    public void RejectedOrganisationApplication_ShouldListEveryoneDeletedWithIt()
    {
        var entry = Entries(
            SoftDeleted("Organisation", 1), SoftDeleted("Person", Sam), SoftDeleted("Person", Jo),
            Enrolment("Modified", Sam, 1, 2, 1, 4), Added("RegulatorComment", 1, new { EnrolmentId = Sam, PersonId = 99 })).Single();

        entry.Title.Should().Be("The organisation's application was rejected");
        entry.Details.Should().Equal("Deleted with it: Sam Smith and Jo Jones");
    }

    [TestMethod]
    public void DeletedOrganisationWithNoRejection_ShouldNotClaimOne() =>
        Titles(SoftDeleted("Organisation", 1)).Should().Equal("The organisation was deleted");

    [TestMethod]
    public void RejectedDelegatedPerson_ShouldNotLookLikeARemoval()
    {
        var entry = Entries(Enrolment("Modified", Jo, 2, 2, 2, 4), Enrolment("Added", Jo, null, null, 3, 1)).Single();

        entry.Title.Should().Be("Jo Jones's application as delegated person was rejected");
        entry.RemovedPersonIds.Should().BeEmpty();
    }

    [TestMethod]
    public void Nomination_ShouldBeRecognised() =>
        Titles(Enrolment("Added", Jo, null, null, 2, 7)).Should().Equal("Jo Jones was nominated as delegated person");

    [TestMethod]
    public void AcceptedNomination_ShouldBeRecognised() =>
        Titles(Enrolment("Modified", Jo, 2, 7, 2, 2)).Should().Equal("Jo Jones accepted a nomination as delegated person");

    [TestMethod]
    public void StatusChange_ShouldShowOldAndNew() =>
        Titles(Enrolment("Modified", Sam, 1, 2, 1, 3))
            .Should().Equal("Sam Smith's enrolment as approved person changed from Pending to Approved");

    [TestMethod]
    public void RoleChange_ShouldShowOldAndNew() =>
        Titles(Modified("PersonOrganisationConnection", Jo, new { PersonRoleId = 2 }, new { PersonRoleId = 1 }))
            .Should().Equal("Jo Jones changed from Employee to Admin");

    [TestMethod]
    public void DelegatedPersonMadeBasicUser_ShouldNotLookLikeARemoval()
    {
        var entry = Entries(
            Modified("Enrolment", Jo,
                new { ConnectionId = Jo, ServiceRoleId = 2, IsDeleted = false },
                new { ConnectionId = Jo, ServiceRoleId = 2, IsDeleted = true }),
            Enrolment("Added", Jo, null, null, 3, 1)).Single();

        entry.Title.Should().Be("Jo Jones stopped being delegated person");
        entry.RemovedPersonIds.Should().BeEmpty();
    }

    [TestMethod]
    public void UnrecognisedChange_ShouldStillAppearWithTheFieldsThatChanged()
    {
        var entry = Entries(Modified(
            "Person", Jo, new { FirstName = "Joe", IsDeleted = false }, new { FirstName = "Jo", IsDeleted = false })).Single();

        entry.Title.Should().Be("Other change");
        entry.Details.Should().Equal("Person modified for Jo Jones (FirstName)");
    }

    [TestMethod]
    public void RowsSavedAtDifferentTimes_ShouldBeSeparateEntriesNewestFirst() =>
        Titles(
            Enrolment("Added", Jo, null, null, 2, 7),
            At(Now.AddTicks(1), Enrolment("Modified", Jo, 2, 7, 2, 2)))
            .Should().Equal(
                "Jo Jones accepted a nomination as delegated person",
                "Jo Jones was nominated as delegated person");

    [TestMethod]
    public void ActorWhoseSignInIdWasCleared_ShouldBeFoundFromOlderAuditRows()
    {
        var row = Added("User", Sam, new { UserId = Actor }, hasActorDetails: false);

        Entries(row).Single().Actor.Should().Be("Sam Smith");
    }

    [TestMethod]
    public void UnknownActor_ShouldShowTheirId() =>
        Entries(Added("User", Jo, hasActorDetails: false)).Single().Actor.Should().Be($"Unknown user {Actor}");

    [TestMethod]
    public void InviteToken_ShouldBeHidden()
    {
        var changes = new AuditEvent(Added("User", Jo, new { InviteToken = "secret" })).FieldChanges();

        changes.Should().ContainSingle().Which.Should().Be(new FieldChange("InviteToken", null, "(hidden)"));
    }

    [TestMethod]
    public void UnreadableValues_ShouldNotFailOrExposeTheText() =>
        new AuditEvent(new AuditEventRow { Entity = "User", Operation = "Added", NewValues = "{\"InviteToken\":\"sec" })
            .FieldChanges().Should().ContainSingle().Which.New.Should().Be("(could not be read)");

    [TestMethod]
    public void ManualDeletion_InTheOldLogFormat_ShouldBeShown()
    {
        var entry = ManualDeletions.Build([Deletion(
            "SP_REMOVE_ORGANISATION_DATA_SOFT",
            "@Organisation_RefNo = 100123;@Enrolment_UUId = x;Script Complete =>  : Rows updated = 8 : Expected Update Row Count = 9")]).Single();

        entry.Title.Should().Be("The organisation and everyone in it were deleted manually");
        entry.Actor.Should().Be("test.operator");
        entry.Details.Should().BeEmpty();
    }

    [TestMethod]
    public void ManualDeletion_ThatChangedNothing_ShouldBeIgnored() =>
        ManualDeletions.Build([Deletion(
            "SP_REMOVE_ORGANISATION_DATA_SOFT", "@Organisation_RefNo = 100123; : Rows updated = 0 : Expected Update Row Count = 0")])
            .Should().BeEmpty();

    [TestMethod]
    [DataRow("ACCOUNT_DELETION_UPDATE", TimelineEntryKind.ManualDeletion)]
    [DataRow("ACCOUNT_DELETION_ROLLBACK", TimelineEntryKind.ManualDeletionRolledBack)]
    [DataRow("SOMETHING_ELSE", TimelineEntryKind.Other)]
    public void ManualDeletion_InTheNewLogFormat_ShouldShowTheChangeNumber(string script, TimelineEntryKind kind)
    {
        var entry = ManualDeletions.Build(
            [Deletion(script, "Change=CHG0000001;OrgRef=100123;RowsUpdated=10;Expected=10")]).Single();

        entry.Kind.Should().Be(kind);
        entry.Details.Should().Equal("Change number: CHG0000001");
    }

    [TestMethod]
    public void RemovedPersonWithNoEvent_ShouldBeReported() =>
        Build(ExampleLtd, [Person(Jo, "Jo", "Jones", status: null)], [], [])
            .Notices.Should().Equal("Jo Jones: Removed, no audit event found.");

    [TestMethod]
    public void RemovedPersonWithAnEvent_ShouldNotBeReported() =>
        Build(ExampleLtd, [Person(Jo, "Jo", "Jones", status: null)], [Enrolment("Deleted", Jo, 3, 1, null, null)], [])
            .Notices.Should().BeEmpty();

    [TestMethod]
    [DataRow(4, "Application rejected, no audit event found.")]
    [DataRow(1, "Organisation deleted, no record of who or why.")]
    public void DeletedOrganisationWithNoEvent_ShouldSayWhatWeKnow(int enrolmentStatus, string expected) =>
        Build(DeletedLtd, [Person(Sam, "Sam", "Smith", enrolmentStatus, isDeleted: true)], [], [])
            .Notices.Should().Equal(
                $"{expected} The organisation was last updated on 2 January 2026, which may be when it happened.");

    [TestMethod]
    public void ManuallyDeletedOrganisation_ShouldNotBeReportedAsUnexplained() =>
        Build(DeletedLtd, [Person(Sam, "Sam", "Smith", isDeleted: true)], [],
            [Deletion("ACCOUNT_DELETION_UPDATE", "Change=CHG0000001;OrgRef=100123;RowsUpdated=10;Expected=10")])
            .Notices.Should().BeEmpty();

    [TestMethod]
    public void UnavailableDeletionLog_ShouldBeReported() =>
        Build(ExampleLtd, People, [], [new ManualDeletionRow { LogIsAvailable = false }])
            .Notices.Should().ContainSingle().Which.Should().Contain("log isn't available");

    [TestMethod]
    public async Task Page_ForOnePerson_ShouldOnlyAskForTheirEvents()
    {
        var sql = Sql(Enrolment("Modified", Jo, 3, 5, 3, 1));

        var response = await Open(sql, ExternalId(Jo).ToString());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.ReadBodyAsString().Should()
            .Contain("Showing only <strong>Jo Jones</strong>")
            .And.Contain("Jo Jones accepted an invitation as basic user")
            .And.Contain("2 January 2026")
            .And.Contain("Audit rows (1)");
        sql.Parameters["audit_events.sql"].Should().BeEquivalentTo(
            new { OrganisationId = 1, OrganisationExternalId = Guid.Empty, PersonId = (int?)Jo });
    }

    [TestMethod]
    public async Task Page_ForEveryone_ShouldNotFilterByPerson()
    {
        var sql = Sql();

        var response = await Open(sql);

        response.ReadBodyAsString().Should().Contain("No events found.").And.NotContain("Showing only");
        sql.Parameters["audit_events.sql"].Should().BeEquivalentTo(
            new { OrganisationId = 1, OrganisationExternalId = Guid.Empty, PersonId = (int?)null });
    }

    [TestMethod]
    [DataRow("not-a-guid")]
    [DataRow("99999999-0000-0000-0000-000000000000")]
    public async Task Page_ForSomeoneElse_ShouldReturnNotFound(string person) =>
        (await Open(Sql(), person)).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [TestMethod]
    public async Task Page_ForAnUnknownOrganisation_ShouldReturnNotFound() =>
        (await Open(new FakePageSql<TimelinePage>().Returns<OrganisationRow>("organisation.sql")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

    [TestMethod]
    public async Task Page_WithTooManyEvents_ShouldSuggestOnePerson()
    {
        var response = await Open(Sql().HasTooManyRows("audit_events.sql"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.ReadBodyAsString().Should().Contain("Open the timeline for one person");
    }

    private static PersonRow[] People =>
        [Person(Sam, "Sam", "Smith"), Person(Jo, "Jo", "Jones"), Person(Alex, "Alex", "Ash")];

    private static TimelineEntry[] Entries(params AuditEventRow[] rows)
    {
        var events = rows.Select(row => new AuditEvent(row)).ToArray();
        var subjects = new AuditSubjects(TimelinePerson.Build(false, People), People, events);
        return AuditTimeline.Build(events, subjects).ToArray();
    }

    private static string[] Titles(params AuditEventRow[] rows) => Entries(rows).Select(entry => entry.Title).ToArray();

    private static TimelineViewModel Build(
        OrganisationRow organisation, PersonRow[] people, AuditEventRow[] audit, ManualDeletionRow[] deletions) =>
        TimelineViewModel.Build(organisation, people, audit, deletions, null);

    private static FakePageSql<TimelinePage> Sql(params AuditEventRow[] audit) =>
        new FakePageSql<TimelinePage>()
            .Returns("organisation.sql", ExampleLtd)
            .Returns("people.sql", People)
            .Returns("audit_events.sql", audit)
            .Returns<ManualDeletionRow>("manual_deletions.sql");

    private static Task<HttpResponseData> Open(FakePageSql<TimelinePage> sql, string? person = null) =>
        new TimelinePage(sql).Run(
            TestHttpRequestData.Get(
                "/api/organisations/100123/timeline",
                person is null ? null : new Dictionary<string, string> { ["person"] = person }),
            "100123");

    private static Guid ExternalId(int id) => new(id, 0, 0, new byte[8]);

    private static PersonRow Person(
        int id, string firstName, string lastName, int? status = 1, bool isDeleted = false) => new()
    {
        ConnectionId = id,
        PersonId = id,
        PersonExternalId = ExternalId(id),
        UserInternalId = id,
        FirstName = firstName,
        LastName = lastName,
        PersonIsDeleted = isDeleted,
        ConnectionIsDeleted = isDeleted,
        UserIsDeleted = isDeleted,
        EnrolmentId = status is null ? null : id,
        EnrolmentStatusId = status,
        EnrolmentIsDeleted = status is null ? null : isDeleted
    };

    private static ManualDeletionRow Deletion(string script, string arguments) => new()
    {
        LogIsAvailable = true, RunDate = Now, SpName = script, SystemUser = "test.operator", Arguments = arguments
    };

    private static AuditEventRow Added(string entity, int id, object? values = null, bool hasActorDetails = true) =>
        Row(entity, "Added", id, null, values ?? new { Id = id }, hasActorDetails);

    private static AuditEventRow Modified(string entity, int id, object oldValues, object newValues) =>
        Row(entity, "Modified", id, oldValues, newValues);

    private static AuditEventRow SoftDeleted(string entity, int id) =>
        Modified(entity, id, new { IsDeleted = false }, new { IsDeleted = true });

    private static AuditEventRow Enrolment(
        string operation, int id, int? oldRole, int? oldStatus, int? newRole, int? newStatus) =>
        Row("Enrolment", operation, id,
            oldRole is null ? null : new { ConnectionId = id, ServiceRoleId = oldRole, EnrolmentStatusId = oldStatus },
            newRole is null ? null : new { ConnectionId = id, ServiceRoleId = newRole, EnrolmentStatusId = newStatus });

    private static AuditEventRow Anonymous(AuditEventRow row) => Copy(row, row.Timestamp, null);

    private static AuditEventRow At(DateTimeOffset timestamp, AuditEventRow row) => Copy(row, timestamp, row.UserId);

    private static AuditEventRow Copy(AuditEventRow row, DateTimeOffset timestamp, Guid? userId) => new()
    {
        Timestamp = timestamp,
        UserId = userId,
        Entity = row.Entity,
        Operation = row.Operation,
        InternalId = row.InternalId,
        OldValues = row.OldValues,
        NewValues = row.NewValues
    };

    private static AuditEventRow Row(
        string entity, string operation, int id, object? oldValues, object? newValues, bool hasActorDetails = true) => new()
    {
        Timestamp = Now,
        UserId = Actor,
        Entity = entity,
        Operation = operation,
        InternalId = id,
        OldValues = oldValues is null ? null : JsonSerializer.Serialize(oldValues),
        NewValues = newValues is null ? null : JsonSerializer.Serialize(newValues),
        ActorFirstName = hasActorDetails ? "Ash" : null,
        ActorLastName = hasActorDetails ? "Actor" : null,
        ActorOrganisation = hasActorDetails ? "Example Ltd" : null
    };
}
