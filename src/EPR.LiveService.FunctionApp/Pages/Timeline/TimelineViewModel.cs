using System.Globalization;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

public sealed class TimelineViewModel
{
    public required string OrganisationName { get; init; }
    public required string ReferenceNumber { get; init; }
    public required string OrganisationLink { get; init; }
    public required string EveryoneLink { get; init; }
    public string? PersonName { get; init; }
    public required IReadOnlyList<string> Notices { get; init; }
    public required IReadOnlyList<TimelineDay> Days { get; init; }

    public static TimelineViewModel Build(
        OrganisationRow organisation,
        IReadOnlyList<PersonRow> personRows,
        IReadOnlyList<AuditEventRow> auditRows,
        IReadOnlyList<ManualDeletionRow> deletionRows,
        Guid? personExternalId)
    {
        var people = TimelinePerson.Build(organisation.IsDeleted, personRows);
        var selected = people.FirstOrDefault(person => person.ExternalId == personExternalId);

        var events = auditRows.Select(row => new AuditEvent(row)).ToArray();
        var subjects = new AuditSubjects(people, personRows, events);
        var entries = AuditTimeline.Build(events, subjects)
            .Concat(ManualDeletions.Build(deletionRows))
            .OrderByDescending(entry => entry.Timestamp)
            .ToArray();

        return new TimelineViewModel
        {
            OrganisationName = organisation.Name,
            ReferenceNumber = organisation.ReferenceNumber,
            OrganisationLink = PageLinks.Organisation(organisation.ReferenceNumber, selected?.ExternalId),
            EveryoneLink = PageLinks.Timeline(organisation.ReferenceNumber),
            PersonName = selected?.Name,
            Notices = MissingEvents.Find(
                organisation,
                selected is null ? people : [selected],
                personRows.Any(row => row.EnrolmentStatusId == Accounts.EnrolmentStatusIds.Rejected),
                entries,
                deletionRows.All(row => row.LogIsAvailable)),
            Days = entries
                .GroupBy(entry => entry.Timestamp.UtcDateTime.Date)
                .Select(day => new TimelineDay(
                    day.Key.ToString("d MMMM yyyy", CultureInfo.InvariantCulture),
                    day.Select(TimelineEntryViewModel.Build).ToArray()))
                .ToArray()
        };
    }
}

public sealed record TimelineDay(string Date, IReadOnlyList<TimelineEntryViewModel> Entries);

public sealed record TimelineEntryViewModel(
    string Time,
    string Title,
    string Actor,
    bool EndedAccess,
    IReadOnlyList<string> Details,
    IReadOnlyList<AuditEventViewModel> AuditEvents)
{
    public static TimelineEntryViewModel Build(TimelineEntry entry) => new(
        entry.Timestamp.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        entry.Title,
        entry.Actor,
        entry.EndedAccess,
        entry.Details,
        entry.AuditEvents.Select(audit => new AuditEventViewModel(
            audit.Row.Id, audit.Row.Entity, audit.Row.Operation, audit.Row.InternalId, audit.FieldChanges())).ToArray());
}

public sealed record AuditEventViewModel(
    long Id,
    string Entity,
    string Operation,
    int? InternalId,
    IReadOnlyList<FieldChange> Changes);
