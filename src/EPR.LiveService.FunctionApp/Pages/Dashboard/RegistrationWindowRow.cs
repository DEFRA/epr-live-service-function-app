namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed class RegistrationWindowRow
{
    public string WindowType { get; init; } = string.Empty;
    public int RegistrationYear { get; init; }
    public DateTime OpeningDate { get; init; }

    /// <summary>
    /// Midnight at the end of the last day, so anything on time is before this.
    /// </summary>
    public DateTime DeadlineDate { get; init; }

    /// <summary>
    /// Midnight at the end of the last day, like the deadline.
    /// </summary>
    public DateTime ClosingDate { get; init; }
}
