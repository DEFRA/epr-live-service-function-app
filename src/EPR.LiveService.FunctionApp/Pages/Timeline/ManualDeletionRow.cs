namespace EPR.LiveService.FunctionApp.Pages.Timeline;

/// <summary>
/// One run of the manual account deletion script. If the log can't be read there is
/// a single row with <see cref="LogIsAvailable"/> false.
/// </summary>
public sealed class ManualDeletionRow
{
    public bool LogIsAvailable { get; init; }
    public DateTimeOffset? RunDate { get; init; }
    public string? SpName { get; init; }
    public string? SystemUser { get; init; }
    public string? Arguments { get; init; }
}
