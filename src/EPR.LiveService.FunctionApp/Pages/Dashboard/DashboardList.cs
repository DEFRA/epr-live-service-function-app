namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

/// <summary>
/// Values for a list's scheme filter, besides a scheme's external ID. Its SQL file uses them too.
/// </summary>
public static class SchemeFilter
{
    public const string AnyScheme = "any";
    public const string NoScheme = "none";
}

public enum ListKind
{
    MissingRegistration,
    MissingPackaging,
    NeverRegistered
}

/// <summary>
/// A list of organisations behind the figures for one deadline.
/// </summary>
public sealed record DashboardList(
    ListKind Kind, string Key, string Title, string Intro, string Link, string? SentByHeading = null, PackagingPeriod? Period = null)
{
    /// <summary>
    /// The scheme filter when a list is first opened. Without one, the last list is over the row limit.
    /// </summary>
    public string? DefaultScheme => Kind == ListKind.NeverRegistered ? SchemeFilter.AnyScheme : null;

    private static readonly (string Name, string Label)[] SchemeGroups =
    [
        ("Same scheme", "Still in the scheme that registered them"),
        ("Other scheme", "Registered by a scheme, now in another one"),
        ("No scheme", "Registered by a scheme, now in no scheme"),
        ("Direct", "Registered directly"),
        ("Member in an earlier file", "In a scheme, and in a packaging file or an older registration"),
        ("Member never in a file", "In a scheme, and never in a submitted file"),
        ("No scheme and in an earlier file", "Not in a scheme, and in a packaging file or an older registration"),
        ("No scheme and never in a file", "Not in a scheme, and never in a submitted file")
    ];

    public static IReadOnlyList<DashboardList> For(Deadline deadline) =>
    [
        MissingRegistration(deadline),
        .. deadline.PackagingPeriods.Select(period => MissingPackaging(deadline, period)),
        NeverRegistered(deadline)
    ];

    public static DashboardList MissingRegistration(Deadline deadline) => new(
        ListKind.MissingRegistration,
        "not-registered",
        $"Registered as {deadline.Key} for {deadline.Year - 1}, not in any {deadline.Year} registration file",
        $"Their {deadline.Year - 1} registration was accepted. No submitted {deadline.Year} file includes them, as a producer or a subsidiary.",
        LinkTo(deadline, "not-registered"),
        $"{deadline.Year - 1} registration sent by");

    public static DashboardList MissingPackaging(Deadline deadline, PackagingPeriod period)
    {
        var size = period.Size == "L" ? "large" : "small";
        return new DashboardList(
            ListKind.MissingPackaging,
            $"packaging-{size}",
            $"Registered as {size} for {deadline.Year}, no accepted packaging data for {period.Name}",
            $"Their {deadline.Year} registration was accepted. They are grouped by the status of any packaging file they are in.",
            LinkTo(deadline, $"packaging-{size}"),
            $"{deadline.Year} registration sent by",
            period);
    }

    public static DashboardList NeverRegistered(Deadline deadline) => new(
        ListKind.NeverRegistered,
        "no-registration",
        $"Organisations in no registration file for {deadline.Year - 1} or {deadline.Year}",
        "Opens on current scheme members. Choose \"Everyone\" or \"Not in a scheme\" to see others. Covers both sizes, because we only know a producer's size from its registration. Leaves out deleted organisations, subsidiaries, scheme operators and regulators.",
        LinkTo(deadline, "no-registration"));

    /// <summary>
    /// The groups found, in the order to show them. Any we don't recognise go last.
    /// </summary>
    public IReadOnlyList<(string Name, string Label)> GroupsIn(IEnumerable<string> found)
    {
        if (Kind == ListKind.MissingPackaging)
        {
            return StatusNames.InOrder(found, []).Select(status => (status, StatusNames.Label(status))).ToArray();
        }

        var names = found.Distinct().ToArray();
        return SchemeGroups.Where(group => names.Contains(group.Name))
            .Concat(names
                .Where(name => !Array.Exists(SchemeGroups, group => group.Name == name))
                .Order(StringComparer.Ordinal)
                .Select(name => (name, $"Other: {name}")))
            .ToArray();
    }

    private static string LinkTo(Deadline deadline, string key) => $"{deadline.Link}&list={key}";
}
