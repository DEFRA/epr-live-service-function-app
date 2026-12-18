namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

/// <summary>
/// Producers by when they were first in a submitted file.
/// </summary>
public abstract class TimingRow
{
    public int BeforeFinalWeek { get; init; }
    public int InFinalWeek { get; init; }
    public int AddedAfterDeadline { get; init; }
    public int FromALateSubmission { get; init; }
}

public sealed class RegistrationTimingRow : TimingRow;

public sealed class PackagingTimingRow : TimingRow;
