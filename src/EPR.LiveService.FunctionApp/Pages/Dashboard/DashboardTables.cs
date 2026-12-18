using System.Globalization;

namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed record TableRow(string Label, IReadOnlyList<string> Cells);

public sealed record DashboardTable(
    string Title, string Intro, string RowHeading, IReadOnlyList<string> Columns, IReadOnlyList<TableRow> Rows, string? Note = null);

/// <summary>
/// The tables that compare registration with packaging data.
/// </summary>
public static class DashboardTables
{
    private const string NotYet = "–";

    private static readonly string[] Kinds = ["Registration", "Packaging data"];

    private static readonly (string Band, int Days, string Label)[] Bands =
    [
        ("Deadline", 0, "By the deadline"),
        ("30", 30, "Within 30 days of the deadline"),
        ("60", 60, "Within 60 days"),
        ("90", 90, "Within 90 days")
    ];

    public static IReadOnlyList<DashboardTable> Build(Deadline deadline, DashboardCounts counts, DateTime now) =>
    [
        Timing(deadline, counts, now),
        Statuses(counts.Submissions),
        Decisions(deadline, counts.Submissions, now),
        Resubmissions(deadline, counts.Resubmissions)
    ];

    private static DashboardTable Timing(Deadline deadline, DashboardCounts counts, DateTime now)
    {
        TimingRow[] columns = [counts.RegistrationTiming, .. counts.Packaging.Select(item => item.Timing)];
        TableRow Row(string label, Func<TimingRow, int> count, bool hasStarted = true) =>
            new(label, columns.Select(column => hasStarted ? Number(count(column)) : NotYet).ToArray());

        var isPast = now >= deadline.DayAfter;
        return new DashboardTable(
            "When producers first appeared",
            "Counts producers, by when they were first in a submitted file. The file may not have been accepted.",
            "First appeared",
            ["Registration", .. counts.Packaging.Select(item => $"Packaging data: {SizeName(item.Period.Size)}, {item.Period.Name}")],
            [
                Row("Before the final week", column => column.BeforeFinalWeek),
                Row("In the final week", column => column.InFinalWeek, now >= deadline.DayAfter.AddDays(-7)),
                Row("After the deadline, in a submission first sent on time", column => column.AddedAfterDeadline, isPast),
                Row("After the deadline, in a submission first sent late", column => column.FromALateSubmission, isPast)
            ]);
    }

    private static DashboardTable Statuses(IReadOnlyList<SubmissionCountRow> rows)
    {
        var acceptedBefore = rows
            .Where(row => row.Status is not ("Accepted" or "Cancelled") && row.FirstAccepted != "Never")
            .Sum(row => row.Submissions);
        return new DashboardTable(
            "Submissions by status",
            "Counts submissions, not producers.",
            "Status now",
            Kinds,
            StatusNames.InOrder(rows.Select(row => row.Status), ["Accepted", "Awaiting"])
                .Select(status => new TableRow(StatusNames.Label(status), PerKind(rows, row => row.Status == status)))
                .ToArray(),
            acceptedBefore == 0
                ? null
                : $"Accepted before, with a newer file or decision since, leaving out cancelled registrations: {Number(acceptedBefore)}. " +
                    "Producers in the file that was accepted may still count as accepted above.");
    }

    private static DashboardTable Decisions(Deadline deadline, IReadOnlyList<SubmissionCountRow> rows, DateTime now)
    {
        var tableRows = new List<TableRow>();
        var hasStarted = true;
        foreach (var (band, days, label) in Bands)
        {
            var hasEnded = now >= deadline.DayAfter.AddDays(days);
            var bands = Bands.TakeWhile(item => item.Days <= days).Select(item => item.Band).ToArray();
            tableRows.Add(new TableRow(
                hasStarted && !hasEnded ? $"{label}, so far" : label,
                hasStarted ? PerKind(rows, row => bands.Contains(row.FirstAccepted)) : [NotYet, NotYet]));
            hasStarted = hasEnded;
        }

        tableRows.Add(new TableRow("At any time", PerKind(rows, row => row.FirstAccepted != "Never")));
        tableRows.Add(new TableRow("All submissions", PerKind(rows, _ => true)));
        return new DashboardTable(
            "How soon submissions were accepted",
            "Counts submissions by when a regulator first accepted them. Each row includes the ones above it.",
            "First accepted",
            Kinds,
            tableRows);
    }

    private static DashboardTable Resubmissions(Deadline deadline, IReadOnlyList<ResubmissionRow> rows)
    {
        var tableRows = new List<TableRow>();
        if (rows.Count > 0)
        {
            var last = rows.Max(row => new DateTime(row.Year, row.Month, 1));
            for (var month = rows.Min(row => new DateTime(row.Year, row.Month, 1)); month <= last; month = month.AddMonths(1))
            {
                var files = rows.Where(row => row.Year == month.Year && row.Month == month.Month).ToArray();
                tableRows.Add(new TableRow(
                    month.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                    [
                        Number(files.Where(row => row.IsRegistration).Sum(row => row.Files)),
                        Number(files.Where(row => !row.IsRegistration).Sum(row => row.Files))
                    ]));
            }
        }

        var closing = deadline.Closings.Select(item => $"{item.LastDay} for {item.Who}");
        return new DashboardTable(
            "Resubmissions",
            "Counts files sent after their submission had already been accepted once.",
            "Month",
            Kinds,
            tableRows,
            $"Last day of the {deadline.Year} registration window: {string.Join(", ", closing)}.");
    }

    private static string[] PerKind(IReadOnlyList<SubmissionCountRow> rows, Func<SubmissionCountRow, bool> isCounted) =>
    [
        Number(rows.Where(row => row.IsRegistration && isCounted(row)).Sum(row => row.Submissions)),
        Number(rows.Where(row => !row.IsRegistration && isCounted(row)).Sum(row => row.Submissions))
    ];

    private static string SizeName(string size) => size == "L" ? "large" : "small";

    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
