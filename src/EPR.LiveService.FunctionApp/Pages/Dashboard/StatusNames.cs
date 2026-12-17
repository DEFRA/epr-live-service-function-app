namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

/// <summary>
/// What the dashboard calls each status from its SQL files, in the order it shows them.
/// </summary>
public static class StatusNames
{
    private static readonly (string Status, string Label)[] Known =
    [
        ("Accepted", "Accepted"),
        ("Awaiting", "Awaiting a decision"),
        ("Queried", "Queried"),
        ("Not applied", "File submitted, application not submitted"),
        ("Rejected", "Rejected or refused"),
        ("Cancelled", "Registration cancelled"),
        ("Replaced", "Left out of the latest file"),
        ("None", "Not in any submitted file")
    ];

    public static string Label(string status) =>
        Array.Find(Known, item => item.Status == status).Label ?? $"Other: {status}";

    /// <summary>
    /// The statuses found, and those to show even when there are none. Any we don't recognise go last.
    /// </summary>
    public static IReadOnlyList<string> InOrder(IEnumerable<string> found, IEnumerable<string> always)
    {
        var statuses = found.Concat(always).Distinct().ToArray();
        return Known.Select(item => item.Status).Where(statuses.Contains)
            .Concat(statuses.Where(status => !Array.Exists(Known, item => item.Status == status)).Order(StringComparer.Ordinal))
            .ToArray();
    }
}
