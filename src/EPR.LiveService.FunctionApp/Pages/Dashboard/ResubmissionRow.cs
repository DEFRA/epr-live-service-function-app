namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed class ResubmissionRow
{
    /// <summary>
    /// False for packaging data.
    /// </summary>
    public bool IsRegistration { get; init; }
    public int Year { get; init; }
    public int Month { get; init; }
    public int Files { get; init; }
}
