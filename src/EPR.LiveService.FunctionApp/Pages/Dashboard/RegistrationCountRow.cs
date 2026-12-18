namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed class RegistrationCountRow
{
    /// <summary>
    /// True for producers registered last year, false for everyone accepted this year.
    /// </summary>
    public bool RegisteredLastYear { get; init; }
    public string Status { get; init; } = string.Empty;
    public int Producers { get; init; }
}
