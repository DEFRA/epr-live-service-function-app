using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

/// <summary>
/// Turns audit rows into timeline entries. Rows with the same timestamp and acting user
/// were saved together, so they are one action. The shapes come from the accounts service.
/// </summary>
public static class AuditTimeline
{
    public static IReadOnlyList<TimelineEntry> Build(
        IReadOnlyCollection<AuditEvent> events,
        AuditSubjects subjects) =>
        events
            .GroupBy(audit => (audit.Row.Timestamp, audit.Row.UserId))
            .Select(action => Describe(action.OrderBy(audit => audit.Row.Id).ToArray(), subjects))
            .OrderByDescending(entry => entry.Timestamp)
            .ToArray();

    private static TimelineEntry Describe(AuditEvent[] action, AuditSubjects subjects)
    {
        var entry = new TimelineEntry
        {
            Timestamp = action[0].Row.Timestamp,
            Actor = subjects.ActorFor(action[0].Row),
            AuditEvents = action,
            Kind = TimelineEntryKind.Other,
            Title = "Other change",
            Details = action.Select(audit => DescribeOther(audit, subjects)).Distinct().ToArray()
        };

        return DescribeOrganisation(entry, action, subjects)
            ?? DescribeRegulatorRemoval(entry, action, subjects)
            ?? DescribeRejectedRole(entry, action, subjects)
            ?? DescribeRemoval(entry, action, subjects)
            ?? DescribeAddedPeople(entry, action, subjects)
            ?? DescribeEnrolments(entry, action, subjects)
            ?? DescribeRoleChanges(entry, action, subjects)
            ?? entry;
    }

    private static TimelineEntry? DescribeOrganisation(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var addedPeople = Names(action.Where(audit => audit.Is("Person") && audit.IsAdded), subjects);
        if (action.Any(audit => audit.Is("Organisation") && audit.IsAdded) && addedPeople.Length > 0)
        {
            return entry with
            {
                Kind = TimelineEntryKind.AccountCreated,
                Title = $"{Join(addedPeople)} created the organisation's account",
                Details = []
            };
        }

        if (!action.Any(audit => audit.Is("Organisation") && audit.WasSoftDeleted))
        {
            return null;
        }

        var deleted = SoftDeletedPeople(action);
        var wasRejected = action.Any(IsNowRejected);
        return entry with
        {
            Kind = wasRejected
                ? TimelineEntryKind.OrganisationApplicationRejected
                : TimelineEntryKind.OrganisationDeleted,
            Title = wasRejected
                ? "The organisation's application was rejected"
                : "The organisation was deleted",
            Details = deleted.Length == 0 ? [] : [$"Deleted with it: {Join(Names(deleted, subjects))}"],
            RemovedPersonIds = PersonIds(deleted, subjects)
        };
    }

    private static TimelineEntry? DescribeRegulatorRemoval(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var removed = SoftDeletedPeople(action);
        if (removed.Length == 0)
        {
            return null;
        }

        var invited = Names(action.Where(audit => audit.Is("Person") && audit.IsAdded), subjects);
        var nominated = Names(action.Where(audit =>
            IsAddedEnrolment(audit, EnrolmentStatusIds.Nominated)), subjects);

        var details = DemotedRoles(action, subjects).ToList();
        if (invited.Length > 0)
        {
            details.Insert(0, $"{Join(invited)} {WasOrWere(invited)} invited to replace them");
        }

        if (nominated.Length > 0)
        {
            details.Insert(0, $"{Join(nominated)} {WasOrWere(nominated)} nominated to replace them");
        }

        var names = Names(removed, subjects);
        return entry with
        {
            Kind = TimelineEntryKind.RemovedByRegulator,
            Title = $"{Join(names)} {WasOrWere(names)} removed as approved person",
            Details = details,
            RemovedPersonIds = PersonIds(removed, subjects)
        };
    }

    private static TimelineEntry? DescribeRejectedRole(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var rejected = action.FirstOrDefault(IsNowRejected);
        return rejected is null ? null : entry with
        {
            Kind = TimelineEntryKind.RoleApplicationRejected,
            Title = $"{subjects.NameFor(rejected)}'s application as {Role(rejected)} was rejected",
            Details = []
        };
    }

    private static TimelineEntry? DescribeRemoval(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var removed = action.Where(audit => audit.Is("Enrolment") && audit.IsDeleted).ToArray();
        if (removed.Length == 0)
        {
            return null;
        }

        var names = Names(removed, subjects);
        return entry with
        {
            Kind = TimelineEntryKind.Removed,
            Title = $"{Join(names)} {WasOrWere(names)} removed",
            Details = removed
                .Select(audit => $"{subjects.NameFor(audit)} was {Role(audit)} ({Status(audit.OldInt("EnrolmentStatusId"))})")
                .Distinct()
                .ToArray(),
            RemovedPersonIds = PersonIds(removed, subjects)
        };
    }

    private static TimelineEntry? DescribeAddedPeople(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var names = Names(action.Where(audit => audit.Is("Person") && audit.IsAdded), subjects);
        var invitation = action.FirstOrDefault(audit => IsAddedEnrolment(audit, EnrolmentStatusIds.Invited));
        return names.Length == 0 || invitation is null ? null : entry with
        {
            Kind = TimelineEntryKind.Invited,
            Title = $"{Join(names)} {WasOrWere(names)} invited as {Role(invitation)}",
            Details = []
        };
    }

    private static TimelineEntry? DescribeEnrolments(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var added = action.FirstOrDefault(audit =>
            IsAddedEnrolment(audit, EnrolmentStatusIds.Nominated) || IsAddedEnrolment(audit, EnrolmentStatusIds.Invited));
        if (added is not null)
        {
            var isNomination = added.NewInt("EnrolmentStatusId") == EnrolmentStatusIds.Nominated;
            return entry with
            {
                Kind = isNomination ? TimelineEntryKind.Nominated : TimelineEntryKind.InvitedAgain,
                Title = isNomination
                    ? $"{subjects.NameFor(added)} was nominated as {Role(added)}"
                    : $"{subjects.NameFor(added)} was invited again as {Role(added)}",
                Details = []
            };
        }

        var changed = action
            .Where(audit => audit.Is("Enrolment") && audit.Changed("EnrolmentStatusId"))
            .ToArray();
        if (changed.Length == 0)
        {
            return null;
        }

        var first = changed[0];
        var name = subjects.NameFor(first);
        var from = first.OldInt("EnrolmentStatusId");
        var to = first.NewInt("EnrolmentStatusId");

        var (kind, title) = (from, to) switch
        {
            (EnrolmentStatusIds.Invited, EnrolmentStatusIds.Enrolled or EnrolmentStatusIds.Pending) =>
                (TimelineEntryKind.InvitationAccepted, $"{name} accepted an invitation as {Role(first)}"),
            (EnrolmentStatusIds.Nominated, EnrolmentStatusIds.Pending) =>
                (TimelineEntryKind.NominationAccepted, $"{name} accepted a nomination as {Role(first)}"),
            _ => (TimelineEntryKind.EnrolmentStatusChanged, DescribeStatusChange(first, subjects))
        };

        return entry with
        {
            Kind = kind,
            Title = title,
            Details = changed.Skip(1).Select(audit => DescribeStatusChange(audit, subjects)).ToArray()
        };
    }

    private static TimelineEntry? DescribeRoleChanges(
        TimelineEntry entry, AuditEvent[] action, AuditSubjects subjects)
    {
        var changes = DemotedRoles(action, subjects).ToList();

        // Editing a delegated person ends that enrolment and adds a basic user one if needed.
        changes.AddRange(action
            .Where(audit => audit.Is("Enrolment") && audit.WasSoftDeleted)
            .Select(audit => $"{subjects.NameFor(audit)} stopped being {Role(audit)}"));

        changes.AddRange(action
            .Where(audit => audit.Is("PersonOrganisationConnection") && audit.Changed("PersonRoleId"))
            .Select(audit =>
                $"{subjects.NameFor(audit)} changed from {PersonRole(audit.OldInt("PersonRoleId"))} "
                + $"to {PersonRole(audit.NewInt("PersonRoleId"))}"));

        return changes.Count == 0 ? null : entry with
        {
            Kind = TimelineEntryKind.RoleChanged,
            Title = changes[0],
            Details = changes.Skip(1).ToArray()
        };
    }

    private static IEnumerable<string> DemotedRoles(AuditEvent[] action, AuditSubjects subjects) =>
        action
            .Where(audit => audit.Is("Enrolment") && audit.Changed("ServiceRoleId"))
            .Select(audit =>
                $"{subjects.NameFor(audit)} changed from {ServiceRoleIds.Name(audit.OldInt("ServiceRoleId"))} "
                + $"to {ServiceRoleIds.Name(audit.NewInt("ServiceRoleId"))}");

    private static string DescribeStatusChange(AuditEvent audit, AuditSubjects subjects) =>
        $"{subjects.NameFor(audit)}'s enrolment as {Role(audit)} changed from "
        + $"{Status(audit.OldInt("EnrolmentStatusId"))} to {Status(audit.NewInt("EnrolmentStatusId"))}";

    private static string DescribeOther(AuditEvent audit, AuditSubjects subjects)
    {
        var fields = audit.Row.Operation == "Modified"
            ? audit.FieldChanges().Select(change => change.Field).Where(field => field != "LastUpdatedOn").ToArray()
            : [];
        var suffix = fields.Length == 0 ? string.Empty : $" ({string.Join(", ", fields)})";
        var about = subjects.PersonFor(audit) is { } person ? $" for {person.Name}" : string.Empty;
        return $"{audit.Row.Entity} {audit.Row.Operation.ToLowerInvariant()}{about}{suffix}";
    }

    private static bool IsNowRejected(AuditEvent audit) =>
        audit.Is("Enrolment")
        && audit.Changed("EnrolmentStatusId")
        && audit.NewInt("EnrolmentStatusId") == EnrolmentStatusIds.Rejected;

    private static bool IsAddedEnrolment(AuditEvent audit, int statusId) =>
        audit.Is("Enrolment") && audit.IsAdded && audit.NewInt("EnrolmentStatusId") == statusId;

    private static AuditEvent[] SoftDeletedPeople(AuditEvent[] action) =>
        action.Where(audit => audit.Is("Person") && audit.WasSoftDeleted).ToArray();

    private static string[] Names(IEnumerable<AuditEvent> events, AuditSubjects subjects) =>
        events.Select(subjects.NameFor).Distinct().ToArray();

    private static int[] PersonIds(IEnumerable<AuditEvent> events, AuditSubjects subjects) =>
        events.Select(audit => subjects.PersonFor(audit)?.PersonId).OfType<int>().Distinct().ToArray();

    private static string Role(AuditEvent audit) =>
        ServiceRoleIds.Name(audit.OldInt("ServiceRoleId") ?? audit.NewInt("ServiceRoleId"));

    private static string Status(int? statusId) => EnrolmentStatusIds.Name(statusId);

    private static string PersonRole(int? id) => id switch
    {
        PersonRoleIds.Admin => "Admin",
        PersonRoleIds.Employee => "Employee",
        PersonRoleIds.Member => "Member",
        _ => $"person role {id?.ToString() ?? "unknown"}"
    };

    private static string WasOrWere(string[] names) => names.Length == 1 ? "was" : "were";

    private static string Join(string[] names) => names.Length < 2
        ? string.Concat(names)
        : $"{string.Join(", ", names[..^1])} and {names[^1]}";
}
