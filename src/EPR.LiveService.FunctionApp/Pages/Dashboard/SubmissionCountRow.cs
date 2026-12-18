namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed class SubmissionCountRow
{
    /// <summary>
    /// False for packaging data.
    /// </summary>
    public bool IsRegistration { get; init; }
    public string Status { get; init; } = string.Empty;

    /// <summary>
    /// "Deadline" if it was accepted by then, otherwise "30", "60" or "90" days after it, "Later" or "Never".
    /// </summary>
    public string FirstAccepted { get; init; } = string.Empty;
    public int Submissions { get; init; }
}
