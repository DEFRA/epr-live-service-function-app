namespace EPR.LiveService.FunctionApp.Pages.Submissions;

/// <summary>
/// One way the organisation appears in one file. The file ID and submission are missing
/// if Synapse has the file's contents but not its details.
/// </summary>
public sealed class FileRow
{
    public string FileName { get; init; } = string.Empty;
    public bool IsRegistration { get; init; }
    public string ReportedUnder { get; init; } = string.Empty;
    public bool IsOwnRow { get; init; }
    public bool IsSubsidiaryRow { get; init; }
    public string? Code { get; init; }
    public string? CodeMeaning { get; init; }
    public string? JoinerDate { get; init; }
    public string? LeaverDate { get; init; }
    public string? FileId { get; init; }
    public string? BlobName { get; init; }
    public string? SubmissionId { get; init; }
    public string? SubmissionPeriod { get; init; }
    public string? SenderExternalId { get; init; }
    public string? SenderReferenceNumber { get; init; }
    public string? SenderName { get; init; }
    public bool? SenderIsOperator { get; init; }
    public string? SchemeExternalId { get; init; }
    public string? SchemeName { get; init; }
}
