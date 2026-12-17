namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed class LatestLoadRow
{
    public DateTimeOffset? EventsLoadedOn { get; init; }
    public DateTimeOffset? RegistrationFilesLoadedOn { get; init; }
    public DateTimeOffset? PackagingFilesLoadedOn { get; init; }
    public DateTimeOffset? EventLoadFinishedOn { get; init; }
    public DateTimeOffset? LastFileSubmittedOn { get; init; }

    /// <summary>
    /// Changes whenever there is new data. Files load after events, so one load can change it twice.
    /// </summary>
    public string Version => $"{EventsLoadedOn:O}|{RegistrationFilesLoadedOn:O}|{PackagingFilesLoadedOn:O}";
}
