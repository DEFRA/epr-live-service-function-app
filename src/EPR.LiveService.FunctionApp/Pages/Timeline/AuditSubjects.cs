using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

/// <summary>
/// Works out who each audit row is about, and who made each change.
/// </summary>
public sealed class AuditSubjects
{
    private const string UnknownPerson = "Someone we can't identify";

    private readonly Dictionary<int, TimelinePerson> _byPersonId = [];
    private readonly Dictionary<int, TimelinePerson> _byUserId = [];
    private readonly Dictionary<int, TimelinePerson> _byConnectionId = [];
    private readonly Dictionary<int, TimelinePerson> _byEnrolmentId = [];
    private readonly Dictionary<string, TimelinePerson> _bySignInId = new(StringComparer.OrdinalIgnoreCase);

    public AuditSubjects(
        IEnumerable<TimelinePerson> people,
        IEnumerable<PersonRow> personRows,
        IReadOnlyCollection<AuditEvent> events)
    {
        IndexPeople(people);
        IndexEnrolments(personRows, events);
        IndexSignInIds(events);
    }

    private void IndexPeople(IEnumerable<TimelinePerson> people)
    {
        foreach (var person in people)
        {
            _byPersonId[person.PersonId] = person;
            if (person.UserInternalId is { } userId)
            {
                _byUserId[userId] = person;
            }

            foreach (var connectionId in person.ConnectionIds)
            {
                _byConnectionId[connectionId] = person;
            }
        }
    }

    private void IndexEnrolments(IEnumerable<PersonRow> personRows, IReadOnlyCollection<AuditEvent> events)
    {
        foreach (var row in personRows.Where(row => row.EnrolmentId is not null))
        {
            _byEnrolmentId[row.EnrolmentId!.Value] = _byPersonId[row.PersonId];
        }

        // Removed enrolments are only in the audit log.
        foreach (var audit in events.Where(audit => audit.Is("Enrolment") && audit.Row.InternalId is not null))
        {
            if (Find(_byConnectionId, audit.LatestInt("ConnectionId")) is { } person)
            {
                _byEnrolmentId[audit.Row.InternalId!.Value] = person;
            }
        }
    }

    // Rejecting an application clears the person's sign-in ID, but older audit rows still have it.
    private void IndexSignInIds(IReadOnlyCollection<AuditEvent> events)
    {
        foreach (var audit in events.Where(audit => audit.Is("User")))
        {
            foreach (var signInId in new[] { audit.Old("UserId"), audit.New("UserId") })
            {
                if (Guid.TryParse(signInId, out var id) && id != Guid.Empty
                    && Find(_byUserId, audit.Row.InternalId) is { } person)
                {
                    _bySignInId[id.ToString()] = person;
                }
            }
        }
    }

    public TimelinePerson? PersonFor(AuditEvent audit) => audit.Row.Entity switch
    {
        "Person" => Find(_byPersonId, audit.Row.InternalId),
        "User" => Find(_byUserId, audit.Row.InternalId),
        "PersonOrganisationConnection" => Find(_byConnectionId, audit.Row.InternalId),
        "Enrolment" => Find(_byConnectionId, audit.LatestInt("ConnectionId"))
            ?? Find(_byEnrolmentId, audit.Row.InternalId),
        // A regulator comment's PersonId is the regulator, so use its enrolment.
        "ApprovedPersonEnrolment" or "DelegatedPersonEnrolment" or "RegulatorComment" =>
            Find(_byEnrolmentId, audit.LatestInt("EnrolmentId")),
        _ => null
    };

    public string NameFor(AuditEvent audit)
    {
        if (PersonFor(audit) is { } person)
        {
            return person.Name;
        }

        var recorded = audit.Is("Person")
            ? PersonNames.FullOrEmail(
                audit.New("FirstName") ?? audit.Old("FirstName"),
                audit.New("LastName") ?? audit.Old("LastName"),
                audit.New("Email") ?? audit.Old("Email"))
            : string.Empty;
        return recorded.Length > 0 ? recorded : UnknownPerson;
    }

    public string ActorFor(AuditEventRow row)
    {
        if (row.UserId is null || row.UserId == Guid.Empty)
        {
            return "Not recorded";
        }

        var name = PersonNames.FullOrEmail(row.ActorFirstName, row.ActorLastName, row.ActorEmail);
        if (name.Length > 0)
        {
            return row.ActorOrganisation is null ? name : $"{name} ({row.ActorOrganisation})";
        }

        return _bySignInId.TryGetValue(row.UserId.Value.ToString(), out var person)
            ? person.Name
            : $"Unknown user {row.UserId}";
    }

    private static TimelinePerson? Find(Dictionary<int, TimelinePerson> people, int? id) =>
        id is null ? null : people.GetValueOrDefault(id.Value);
}
