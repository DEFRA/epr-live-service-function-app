namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

/// <summary>
/// A file or application submitted, or a regulator's decision.
/// </summary>
public sealed class ActivityRow
{
    public DateTimeOffset CreatedOn { get; init; }
    public string Type { get; init; } = string.Empty;
    public string? Decision { get; init; }
    public bool HasFileId { get; init; }
    public string? SubmissionType { get; init; }
    public string? SubmissionPeriod { get; init; }
    public string? SenderReferenceNumber { get; init; }
    public string? SenderName { get; init; }
    public string? SchemeName { get; init; }

    public string TimeText => PageDates.FormatWithTime(CreatedOn);

    public string EventText => Type switch
    {
        "Submitted" => "File submitted",
        "RegistrationApplicationSubmitted" => "Application submitted",
        "PackagingResubmissionApplicationSubmitted" => "Resubmission application submitted",
        // Regulators see a decision on a whole registration, which has no file ID, as granted or refused.
        "RegulatorRegistrationDecision" when !HasFileId && Decision == "Accepted" => "Decision: Granted",
        "RegulatorRegistrationDecision" when !HasFileId && Decision == "Rejected" => "Decision: Refused",
        "RegulatorRegistrationDecision" or "RegulatorPoMDecision" => $"Decision: {Decision ?? "none given"}",
        _ => $"Other: {Type}"
    };

    public string SubmissionText => SubmissionType switch
    {
        "Registration" => "Registration",
        "Producer" => "Packaging data",
        null => "Submission not found",
        _ => $"Other: {SubmissionType}"
    };

    public string SenderText => SchemeName ?? SenderName ?? "Not found";
    public string? SenderLink => SenderReferenceNumber is null ? null : PageLinks.Organisation(SenderReferenceNumber);
}
