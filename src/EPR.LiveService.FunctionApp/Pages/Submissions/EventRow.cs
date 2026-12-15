namespace EPR.LiveService.FunctionApp.Pages.Submissions;

public sealed class EventRow
{
    public string SubmissionEventId { get; init; } = string.Empty;
    public string SubmissionId { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string? FileId { get; init; }
    public string? Decision { get; init; }
    public string? Comments { get; init; }
    public DateTimeOffset CreatedOn { get; init; }
}
