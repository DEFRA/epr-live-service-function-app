using System.Globalization;

namespace EPR.LiveService.FunctionApp.Pages.Submissions;

public sealed class SubmissionsViewModel
{
    public required string OrganisationName { get; init; }
    public required string ReferenceNumber { get; init; }
    public required string OrganisationLink { get; init; }
    public required string PageLink { get; init; }

    /// <summary>Only set for an operator, whose own submissions are somewhere else.</summary>
    public string? SubmissionEventsLink { get; init; }

    public string? On { get; init; }
    public string? OnText { get; init; }
    public required IReadOnlyList<string> FilesWithoutDetails { get; init; }
    public required IReadOnlyList<PeriodViewModel> Registrations { get; init; }
    public required IReadOnlyList<PeriodViewModel> PackagingData { get; init; }

    public static SubmissionsViewModel Build(
        OrganisationRow organisation, IReadOnlyList<FileRow> fileRows, IReadOnlyList<EventRow> eventRows, DateOnly? on)
    {
        // Include everything on the chosen day, in UTC like the dates on the page.
        DateTimeOffset? before = on is { } date
            ? new DateTimeOffset(date.AddDays(1), TimeOnly.MinValue, TimeSpan.Zero)
            : null;
        var events = eventRows
            .Where(row => before is null || row.CreatedOn < before)
            .ToLookup(row => row.SubmissionId, StringComparer.OrdinalIgnoreCase);
        var submissions = fileRows
            .Select(row => row.SubmissionId)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(id => id, id => new SubmissionEvents(events[id]), StringComparer.OrdinalIgnoreCase);

        var fileIds = fileRows
            .Select(row => row.FileId)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var notSentYet = eventRows
            .Where(row => row.Type == "Submitted" && row.FileId is not null)
            .GroupBy(row => row.FileId!, StringComparer.OrdinalIgnoreCase)
            .Where(rows => rows.Min(row => row.CreatedOn) >= before)
            .Select(rows => rows.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = fileRows
            .Where(row => HasDetails(row) && !notSentYet.Contains(row.FileId!))
            .GroupBy(row => row.FileId!, StringComparer.OrdinalIgnoreCase)
            .Select(rows => new SubmittedFile(
                organisation.ReferenceNumber, rows.ToArray(), submissions[rows.First().SubmissionId!], fileIds))
            .ToArray();

        return new SubmissionsViewModel
        {
            OrganisationName = organisation.Name,
            ReferenceNumber = organisation.ReferenceNumber,
            OrganisationLink = PageLinks.Organisation(organisation.ReferenceNumber),
            PageLink = PageLinks.Submissions(organisation.ReferenceNumber),
            SubmissionEventsLink = organisation.IsComplianceScheme
                ? PageLinks.SubmissionEvents(organisation.ReferenceNumber)
                : null,
            On = on?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            OnText = on is { } day ? PageDates.Format(day.ToDateTime(TimeOnly.MinValue)) : null,
            FilesWithoutDetails = fileRows
                .Where(row => !HasDetails(row)).Select(row => row.FileName).Distinct().Order().ToArray(),
            Registrations = BuildPeriods(files.Where(file => file.IsRegistration)),
            PackagingData = BuildPeriods(files.Where(file => !file.IsRegistration))
        };
    }

    private static bool HasDetails(FileRow row) => row.FileId is not null && row.SubmissionId is not null;

    private static PeriodViewModel[] BuildPeriods(IEnumerable<SubmittedFile> files) => files
        .GroupBy(file => file.Period, StringComparer.OrdinalIgnoreCase)
        .OrderByDescending(period => Year(period.Key))
        .ThenByDescending(period => period.Max(file => file.SubmittedOn))
        .Select(period => PeriodViewModel.Build(period.Key, period.ToArray()))
        .ToArray();

    // Periods end with a year, usually in full, such as "January to June 2025".
    private static int Year(string period)
    {
        if (!int.TryParse(period.Split(' ')[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var year))
        {
            return 0;
        }

        return year < 100 ? year + 2000 : year;
    }
}

public sealed record PeriodViewModel(
    string Name,
    IReadOnlyList<SubmittedFile> LatestAccepted,
    IReadOnlyList<SubmittedFile> Files,
    IReadOnlyList<string> Notices)
{
    public static PeriodViewModel Build(string name, IReadOnlyList<SubmittedFile> files)
    {
        var accepted = files.Where(file => file.Acceptance is not null).ToArray();
        // A sender is a producer, or one scheme that an operator runs.
        var latest = accepted
            .GroupBy(file => file.SenderKey, StringComparer.OrdinalIgnoreCase)
            .Select(sender => sender.MaxBy(file => file.Acceptance!.DecidedOn)!)
            .OrderByDescending(file => file.Acceptance!.DecidedOn)
            .ToArray();

        return new PeriodViewModel(
            name,
            latest,
            files.OrderByDescending(file => file.SubmittedOn).ToArray(),
            BuildNotices(accepted, latest, files).ToArray());
    }

    private static IEnumerable<string> BuildNotices(
        SubmittedFile[] accepted, SubmittedFile[] latest, IReadOnlyList<SubmittedFile> files)
    {
        if (latest.Length > 1)
        {
            yield return $"{latest.Length} senders have an accepted file for this period.";
        }

        foreach (var file in latest)
        {
            var lastSubmitted = accepted
                .Where(other => string.Equals(other.SenderKey, file.SenderKey, StringComparison.OrdinalIgnoreCase))
                .MaxBy(other => other.SubmittedOn);
            if (lastSubmitted != file)
            {
                // An operator can run several schemes, so its name alone might not say which sender this is.
                var sender = file.Scheme is null ? file.SenderName : $"{file.SenderName} ({file.Scheme})";
                yield return $"{sender} submitted a different accepted file last: "
                    + $"{lastSubmitted!.FileId}, on {lastSubmitted.SubmittedText}.";
            }
        }

        foreach (var file in latest.Where(file => file.LaterAcceptanceWithoutOrganisation is not null))
        {
            yield return $"{file.SenderName} had a later file accepted for the same submission, on "
                + $"{PageDates.Format(file.LaterAcceptanceWithoutOrganisation!.DecidedOn)}, that doesn't include this organisation.";
        }

        // These have no file ID, and no file was submitted before them.
        foreach (var submission in files.DistinctBy(file => file.SubmissionId, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var decision in submission.Events.Decisions.Where(decision => decision.FileId is null))
            {
                yield return $"{decision.Name} on {PageDates.Format(decision.DecidedOn)} for submission "
                    + $"{submission.SubmissionId}. We can't tell which file this was about.";
            }
        }
    }
}
