namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

/// <summary>
/// One of the two deadlines in a registration year. Packaging data is due on the same day.
/// </summary>
public sealed record Deadline(
    int Year, bool IsLarge, DateTime OpensOn, IReadOnlyList<DateTime> LastDays, IReadOnlyList<WindowClosing> Closings)
{
    public string Key => IsLarge ? "large" : "small";
    public string Size => IsLarge ? "L" : "S";
    public string Link => $"/api/dashboard/{Year}?deadline={Key}";

    /// <summary>
    /// Midnight at the end of the last day. Anything on time is before this.
    /// </summary>
    public DateTime DayAfter => LastDays[^1].AddDays(1);

    // Schemes and direct producers have their own windows. If their deadlines ever differ, show both.
    public string DateText => string.Join(" and ", LastDays.Select(PageDates.Format));

    /// <summary>
    /// The packaging periods due, as they are written in the files, and the producers they are for.
    /// </summary>
    public IReadOnlyList<PackagingPeriod> PackagingPeriods => IsLarge
        ? [new($"{Year - 1}-H1", "L", $"January to June {Year - 1}")]
        :
        [
            new($"{Year - 1}-H2", "L", $"July to December {Year - 1}"),
            new($"{Year - 1}-P0", "S", $"January to December {Year - 1}")
        ];

    public static IReadOnlyList<Deadline> FromWindows(IEnumerable<RegistrationWindowRow> windows) => windows
        .Where(window => IsFor(window, "LargeProducer") || IsFor(window, "SmallProducer"))
        .GroupBy(window => (window.RegistrationYear, IsLarge: IsFor(window, "LargeProducer")))
        .Select(group => new Deadline(
            group.Key.RegistrationYear,
            group.Key.IsLarge,
            group.Min(window => window.OpeningDate),
            group.Select(window => window.DeadlineDate.AddTicks(-1).Date).Distinct().Order().ToArray(),
            group.OrderBy(window => window.ClosingDate)
                .Select(window => new WindowClosing(
                    window.WindowType.StartsWith("Cso", StringComparison.OrdinalIgnoreCase) ? "schemes" : "direct producers",
                    PageDates.Format(window.ClosingDate.AddTicks(-1))))
                .ToArray()))
        .OrderBy(deadline => deadline.Year)
        .ThenByDescending(deadline => deadline.IsLarge)
        .ToArray();

    /// <summary>
    /// The deadline whose window opened most recently, or the first one if none has opened.
    /// </summary>
    public static Deadline? Current(IReadOnlyList<Deadline> deadlines, DateTime now) =>
        deadlines.Where(deadline => deadline.OpensOn <= now).MaxBy(deadline => deadline.OpensOn)
        ?? deadlines.FirstOrDefault();

    private static bool IsFor(RegistrationWindowRow window, string size) =>
        window.WindowType.EndsWith(size, StringComparison.OrdinalIgnoreCase);
}

public sealed record WindowClosing(string Who, string LastDay);

public sealed record PackagingPeriod(string Code, string Size, string Name);
