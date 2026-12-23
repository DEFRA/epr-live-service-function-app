namespace EPR.LiveService.FunctionApp.Pages.Submissions;

/// <summary>
/// One submitted file that includes the organisation.
/// </summary>
public sealed class SubmittedFile
{
    private readonly FileRow _file;

    /// <param name="organisationReference">The organisation the page is about.</param>
    /// <param name="rows">Each way it appears in this file.</param>
    /// <param name="events">The events of the submission the file belongs to.</param>
    /// <param name="fileIds">Every file that includes the organisation.</param>
    public SubmittedFile(
        string organisationReference, IReadOnlyList<FileRow> rows, SubmissionEvents events, IReadOnlySet<string> fileIds)
    {
        _file = rows[0];
        Events = events;
        SubmittedOn = events.SubmittedOn(FileId);
        Acceptance = events.AcceptanceOf(FileId);
        Decisions = events.DecisionsFor(FileId).Select(DecisionViewModel.Build).ToArray();

        if (Acceptance is not null
            && events.LatestAcceptance is { FileId: { } latestFileId } latest
            && latest.DecidedOn > Acceptance.DecidedOn
            && !fileIds.Contains(latestFileId))
        {
            LaterAcceptanceWithoutOrganisation = latest;
        }

        SentByOrganisation = _file.SenderReferenceNumber == organisationReference;
        SenderIsUnexpected = _file.SenderIsOperator == false
            && rows.All(row => row.ReportedUnder != _file.SenderReferenceNumber);
        ReportedUnder = rows
            .Select(row => row.ReportedUnder)
            .Where(reference => reference != organisationReference)
            .Distinct()
            .Select(reference => new ReportedUnderViewModel(reference, PageLinks.Organisation(reference)))
            .ToArray();
        OnlySubsidiariesListed = !rows.Any(row => row.IsOwnRow || row.IsSubsidiaryRow);
        Codes = rows
            .Where(row => row.Code is not null || row.JoinerDate is not null || row.LeaverDate is not null)
            .Select(row => new CodeViewModel(row.Code, row.CodeMeaning, row.JoinerDate, row.LeaverDate))
            .Distinct()
            .ToArray();
    }

    public SubmissionEvents Events { get; }
    public DateTimeOffset? SubmittedOn { get; }
    public Decision? Acceptance { get; }
    public Decision? LaterAcceptanceWithoutOrganisation { get; }
    public IReadOnlyList<DecisionViewModel> Decisions { get; }
    public bool SentByOrganisation { get; }

    /// <summary>
    /// The sender isn't an operator, and the file reports for a different producer. The
    /// reference number in the file could be a mistake.
    /// </summary>
    public bool SenderIsUnexpected { get; }

    public IReadOnlyList<ReportedUnderViewModel> ReportedUnder { get; }
    public bool OnlySubsidiariesListed { get; }
    public IReadOnlyList<CodeViewModel> Codes { get; }

    public string FileId => _file.FileId!;
    public string? BlobName => string.IsNullOrWhiteSpace(_file.BlobName) ? null : _file.BlobName.Trim();

    /// <summary>The blob name, or the file ID if Synapse has no blob name.</summary>
    public string Name => BlobName ?? $"file ID {FileId}";

    public string SubmissionId => _file.SubmissionId!;
    public bool IsRegistration => _file.IsRegistration;
    public string Period =>
        string.IsNullOrWhiteSpace(_file.SubmissionPeriod) ? "No period recorded" : _file.SubmissionPeriod.Trim();

    public string SenderKey => $"{_file.SenderExternalId}/{_file.SchemeExternalId}";
    public string SenderName => _file.SenderName ?? $"Unknown organisation (external ID {_file.SenderExternalId ?? "not recorded"})";
    public string? SenderReferenceNumber => _file.SenderReferenceNumber;
    public string? SenderLink =>
        _file.SenderReferenceNumber is null ? null : PageLinks.Organisation(_file.SenderReferenceNumber);

    // Keep the scheme's external ID if there is no scheme to match it.
    public string? Scheme => _file.SchemeName ?? _file.SchemeExternalId;

    public string SubmittedText => SubmittedOn is { } date ? PageDates.FormatWithTime(date) : "Not recorded";
    public string? ApplicationSubmittedText =>
        Events.ApplicationSubmittedOn(FileId) is { } date ? PageDates.FormatWithTime(date) : null;
    public string? AcceptedText => Acceptance is null ? null : PageDates.FormatWithTime(Acceptance.DecidedOn);
    public string? CancelledText => Events.CancelledOn is { } date ? PageDates.FormatWithTime(date) : null;
}

public sealed record ReportedUnderViewModel(string ReferenceNumber, string Link);

public sealed record CodeViewModel(string? Code, string? Meaning, string? JoinerDate, string? LeaverDate);

public sealed record DecisionViewModel(string Name, string Date, string? Comments, bool FileIsWorkedOut)
{
    public static DecisionViewModel Build(Decision decision) => new(
        decision.Name,
        PageDates.FormatWithTime(decision.DecidedOn),
        string.IsNullOrWhiteSpace(decision.Comments) ? null : decision.Comments.Trim(),
        decision.FileIsWorkedOut);
}
