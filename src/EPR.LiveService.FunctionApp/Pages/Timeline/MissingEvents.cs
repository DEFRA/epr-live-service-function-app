using System.Globalization;
using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

/// <summary>
/// Says when someone has left but nothing on the timeline explains it.
/// </summary>
public static class MissingEvents
{
    public static IReadOnlyList<string> Find(
        OrganisationRow organisation,
        IReadOnlyCollection<TimelinePerson> people,
        bool hasRejectedEnrolment,
        IReadOnlyCollection<TimelineEntry> entries,
        bool deletionLogIsAvailable)
    {
        var explained = entries.SelectMany(entry => entry.RemovedPersonIds).ToHashSet();

        var notices = people
            .Where(person => person.Status is UserStatus.Removed or UserStatus.RemovedByRegulator
                && !explained.Contains(person.PersonId))
            .Select(person => $"{person.Name}: {person.Status.DisplayName()}, no audit event found.")
            .ToList();

        var organisationIsExplained = entries.Any(entry => entry.Kind is TimelineEntryKind.ManualDeletion
            or TimelineEntryKind.OrganisationApplicationRejected
            or TimelineEntryKind.OrganisationDeleted);
        if (organisation.IsDeleted && !organisationIsExplained)
        {
            var reason = hasRejectedEnrolment
                ? "Application rejected, no audit event found."
                : "Organisation deleted, no record of who or why.";
            var lastUpdated = organisation.LastUpdatedOn.UtcDateTime
                .ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
            notices.Add($"{reason} The organisation was last updated on {lastUpdated}, which may be when it happened.");
        }

        if (!deletionLogIsAvailable)
        {
            notices.Add("The manual account deletion log isn't available, so manual deletions aren't shown.");
        }

        return notices;
    }
}
