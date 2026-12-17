using System.Globalization;

namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed record StatusCount(string Label, int Count, int Total)
{
    public string CountText => Count.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>
    /// Rounds towards the middle, so a few stragglers never look like none.
    /// </summary>
    public string PercentText
    {
        get
        {
            if (Total == 0 || Count == 0)
            {
                return string.Empty;
            }

            var percent = 100m * Count / Total;
            return percent switch
            {
                < 1 => "under 1%",
                > 99 and < 100 => "over 99%",
                _ => $"{Math.Round(percent, MidpointRounding.AwayFromZero)}%"
            };
        }
    }
}

public sealed record Panel(
    string Title,
    string Headline,
    string HeadlineText,
    string BreakdownTitle,
    IReadOnlyList<StatusCount> Statuses,
    string ListText,
    string ListLink);

public sealed record DeadlineLink(string Text, string Link, bool IsSelected);

public sealed record DashboardViewModel(
    int Year,
    string DeadlineText,
    string TimeToDeadline,
    IReadOnlyList<DeadlineLink> Years,
    IReadOnlyList<DeadlineLink> Deadlines,
    IReadOnlyList<Panel> Panels,
    IReadOnlyList<DashboardTable> Tables,
    DashboardList NeverRegistered,
    IReadOnlyList<ActivityRow> Activity,
    string LoadedText,
    string LastFileText,
    string? StaleText)
{
    public static DashboardViewModel Build(
        Deadline deadline,
        IReadOnlyList<Deadline> deadlines,
        Cached<LatestLoadRow> load,
        Cached<DashboardCounts> counts,
        DateTimeOffset now)
    {
        var oldest = load.RefreshedOn < counts.RefreshedOn ? load.RefreshedOn : counts.RefreshedOn;
        return new DashboardViewModel(
            deadline.Year,
            deadline.DateText,
            TimeTo(deadline.LastDays[^1], now),
            deadlines.Select(item => item.Year).Distinct()
                .Select(year => new DeadlineLink(
                    year.ToString(CultureInfo.InvariantCulture), $"/api/dashboard/{year}", year == deadline.Year))
                .ToArray(),
            deadlines.Where(item => item.Year == deadline.Year)
                .Select(item => new DeadlineLink(item.DateText, item.Link, item == deadline))
                .ToArray(),
            [RegistrationPanel(deadline, counts.Value.Registration), .. counts.Value.Packaging.Select(item => PackagingPanel(deadline, item))],
            DashboardTables.Build(deadline, counts.Value, now.UtcDateTime),
            DashboardList.NeverRegistered(deadline),
            counts.Value.Activity,
            load.Value.EventLoadFinishedOn is { } loaded ? PageDates.FormatWithTime(loaded) : "Not recorded",
            load.Value.LastFileSubmittedOn is { } submitted ? PageDates.FormatWithTime(submitted) : "Not recorded",
            load.RefreshFailed || counts.RefreshFailed ? PageDates.FormatWithTime(oldest) : null);
    }

    private static Panel RegistrationPanel(Deadline deadline, IReadOnlyList<RegistrationCountRow> rows)
    {
        var lastYear = rows.Where(row => row.RegisteredLastYear).Select(row => (row.Status, row.Producers)).ToArray();
        var size = SizeName(deadline.Size);
        return new Panel(
            $"Registration: {size} producers",
            Number(rows.Where(row => !row.RegisteredLastYear).Sum(row => row.Producers)),
            $"{size} producers have an accepted {deadline.Year} registration",
            $"Of the {Number(lastYear.Sum(row => row.Producers))} registered as {size} for {deadline.Year - 1}, this year:",
            Statuses(lastYear),
            "List those not in any submitted file",
            DashboardList.MissingRegistration(deadline).Link);
    }

    private static Panel PackagingPanel(Deadline deadline, PackagingCounts counts)
    {
        var rows = counts.Rows.Select(row => (row.Status, row.Producers)).ToArray();
        var size = SizeName(counts.Period.Size);
        return new Panel(
            $"Packaging data: {size} producers, {counts.Period.Name}",
            Number(rows.Where(row => row.Status == "Accepted").Sum(row => row.Producers)),
            $"registered {size} producers have accepted packaging data",
            $"Of the {Number(rows.Sum(row => row.Producers))} with an accepted {deadline.Year} registration as {size}:",
            Statuses(rows),
            "List those without accepted packaging data",
            DashboardList.MissingPackaging(deadline, counts.Period).Link);
    }

    private static StatusCount[] Statuses(IReadOnlyCollection<(string Status, int Producers)> rows)
    {
        var total = rows.Sum(row => row.Producers);
        int CountOf(string status) => rows.Where(row => row.Status == status).Sum(row => row.Producers);

        return StatusNames.InOrder(rows.Select(row => row.Status), ["Accepted", "Awaiting", "None"])
            .Select(status => new StatusCount(StatusNames.Label(status), CountOf(status), total))
            .ToArray();
    }

    private static string TimeTo(DateTime lastDay, DateTimeOffset now)
    {
        var days = (lastDay.Date - now.UtcDateTime.Date).Days;
        return days switch
        {
            0 => "today",
            1 => "tomorrow",
            -1 => "yesterday",
            > 0 => $"in {Number(days)} days",
            _ => $"{Number(-days)} days ago"
        };
    }

    private static string SizeName(string size) => size == "L" ? "large" : "small";

    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
