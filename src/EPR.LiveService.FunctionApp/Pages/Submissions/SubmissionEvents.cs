namespace EPR.LiveService.FunctionApp.Pages.Submissions;

/// <summary>
/// A regulator's decision. <see cref="FileIsWorkedOut"/> is true if the event had no file ID.
/// </summary>
public sealed record Decision(
    string Name, string? Comments, DateTimeOffset DecidedOn, string? FileId, bool FileIsWorkedOut)
{
    public bool IsAccepted => Name is "Accepted" or "Granted";
    public bool IsCancelled => Name is "Cancelled";
}

/// <summary>
/// What happened to one submission, and which file each event is about.
/// </summary>
public sealed class SubmissionEvents
{
    private readonly EventRow[] _submitted;
    private readonly EventRow[] _applications;

    public IReadOnlyList<Decision> Decisions { get; }

    public SubmissionEvents(IEnumerable<EventRow> events)
    {
        // The ID keeps events saved at the same time in the same order on every load.
        var ordered = events
            .OrderBy(row => row.CreatedOn)
            .ThenBy(row => row.SubmissionEventId, StringComparer.Ordinal)
            .ToArray();
        _submitted = ordered.Where(row => row.Type == "Submitted" && row.FileId is not null).ToArray();
        _applications = ordered.Where(row => row.Type.EndsWith("ApplicationSubmitted", StringComparison.Ordinal)).ToArray();
        Decisions = ordered.Where(row => row.Type.EndsWith("Decision", StringComparison.Ordinal)).Select(BuildDecision).ToArray();
    }

    /// <summary>
    /// When the registration was cancelled. This is final, and covers every file in it.
    /// </summary>
    public DateTimeOffset? CancelledOn => Decisions.LastOrDefault(decision => decision.IsCancelled)?.DecidedOn;

    public DateTimeOffset? SubmittedOn(string fileId) =>
        Array.Find(_submitted, row => IsSame(row.FileId, fileId))?.CreatedOn;

    public DateTimeOffset? ApplicationSubmittedOn(string fileId) =>
        _applications.LastOrDefault(row => IsSame(row.FileId ?? LastFileBefore(row.CreatedOn), fileId))?.CreatedOn;

    public IReadOnlyList<Decision> DecisionsFor(string fileId) =>
        Decisions.Where(decision => IsSame(decision.FileId, fileId)).ToArray();

    /// <summary>
    /// The decision that accepted a file, unless a later decision replaced it.
    /// </summary>
    public Decision? AcceptanceOf(string fileId) =>
        CancelledOn is null && DecisionsFor(fileId).LastOrDefault() is { IsAccepted: true } decision ? decision : null;

    /// <summary>
    /// The submission's latest acceptance, whether or not that file includes the organisation.
    /// </summary>
    public Decision? LatestAcceptance => _submitted
        .Select(row => AcceptanceOf(row.FileId!))
        .OfType<Decision>()
        .MaxBy(decision => decision.DecidedOn);

    public static bool IsSame(string? left, string? right) =>
        left is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private Decision BuildDecision(EventRow row)
    {
        var name = row.Decision?.Trim();
        // The first decision on a registration, from 2025 on, has no file ID. Regulators see
        // these as granted or refused.
        var isWholeRegistration = row.Type == "RegulatorRegistrationDecision" && row.FileId is null;
        name = name switch
        {
            null or "" => "No decision given",
            "Accepted" when isWholeRegistration => "Granted",
            "Rejected" when isWholeRegistration => "Refused",
            _ => name
        };

        var fileId = row.FileId ?? LastFileBefore(row.CreatedOn);
        return new Decision(name, row.Comments, row.CreatedOn, fileId, row.FileId is null && fileId is not null);
    }

    // The regulator service and the Synapse status views match events to files in the same way.
    private string? LastFileBefore(DateTimeOffset date) =>
        _submitted.LastOrDefault(row => row.CreatedOn <= date)?.FileId;
}
