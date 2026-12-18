using EPR.LiveService.FunctionApp.Pages.Dashboard;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class DashboardTablesTests
{
    private static readonly Deadline Large = new(
        2027, true, new DateTime(2026, 7, 1), [new DateTime(2026, 10, 1)],
        [new WindowClosing("direct producers", "31 December 2027"), new WindowClosing("schemes", "28 January 2028")]);

    [TestMethod]
    public void Timing_ShouldCompareRegistrationWithPackaging()
    {
        var table = Build("2026-12-17")[0];

        table.Columns.Should().Equal("Registration", "Packaging data: large, January to June 2026");
        table.Rows.Select(row => string.Join("|", row.Cells)).Should().Equal("10|50", "20|60", "30|70", "40|80");
    }

    [DataTestMethod]
    [DataRow("2026-09-24", "10", "–", "–")]
    [DataRow("2026-09-25", "10", "20", "–")]
    [DataRow("2026-10-01T23:59:59", "10", "20", "–")]
    [DataRow("2026-10-02", "10", "20", "30")]
    public void Timing_ShouldNotCountAPeriodThatHasNotStarted(string now, string before, string finalWeek, string after) =>
        Build(now)[0].Rows.Take(3).Select(row => row.Cells[0]).Should().Equal(before, finalWeek, after);

    [TestMethod]
    public void Statuses_ShouldShowUnknownOnesAndSayWhichWereAcceptedBefore()
    {
        var table = Build("2026-12-17",
            Submissions(true, "Awaiting", "30", 2), Submissions(true, "Awaiting", "Never", 5),
            Submissions(false, "Rejected", "60", 3), Submissions(true, "Cancelled", "30", 4),
            Submissions(false, "Paused", "Never", 1))[1];

        table.Rows.Select(row => $"{row.Label}|{string.Join("|", row.Cells)}")
            .Should().Equal("Accepted|0|0", "Awaiting a decision|7|0", "Rejected or refused|0|3",
                "Registration cancelled|4|0", "Other: Paused|0|1");
        table.Note.Should().StartWith("Accepted before, with a newer file or decision since, leaving out cancelled registrations: 5.");
    }

    [TestMethod]
    public void Decisions_ShouldAddUpAndMarkThePeriodStillRunning()
    {
        var table = Build("2026-12-17",
            Submissions(true, "Accepted", "Deadline", 1), Submissions(true, "Accepted", "30", 2),
            Submissions(true, "Accepted", "60", 4), Submissions(true, "Accepted", "90", 8),
            Submissions(true, "Accepted", "Later", 16), Submissions(true, "Awaiting", "Never", 32))[2];

        table.Rows.Select(row => $"{row.Label}|{row.Cells[0]}").Should().Equal(
            "By the deadline|1", "Within 30 days of the deadline|3", "Within 60 days|7", "Within 90 days, so far|15",
            "At any time|31", "All submissions|63");
    }

    [TestMethod]
    public void Decisions_BeforeTheDeadline_ShouldLeaveLaterPeriodsEmpty() =>
        Build("2026-09-01", Submissions(true, "Accepted", "Deadline", 1))[2].Rows
            .Select(row => $"{row.Label}|{row.Cells[0]}").Take(3)
            .Should().Equal("By the deadline, so far|1", "Within 30 days of the deadline|–", "Within 60 days|–");

    [TestMethod]
    public void Resubmissions_ShouldIncludeMonthsWithNone()
    {
        var table = DashboardTables.Build(
            Large,
            Counts([], [Resubmission(true, 2026, 11, 3), Resubmission(false, 2026, 11, 4), Resubmission(false, 2027, 1, 5)]),
            new DateTime(2027, 1, 20))[3];

        table.Rows.Select(row => $"{row.Label}|{string.Join("|", row.Cells)}")
            .Should().Equal("November 2026|3|4", "December 2026|0|0", "January 2027|0|5");
        table.Note.Should().Be(
            "Last day of the 2027 registration window: 31 December 2027 for direct producers, 28 January 2028 for schemes.");
    }

    private static IReadOnlyList<DashboardTable> Build(string now, params SubmissionCountRow[] submissions) =>
        DashboardTables.Build(
            Large, Counts(submissions, []), DateTime.Parse(now, System.Globalization.CultureInfo.InvariantCulture));

    private static DashboardCounts Counts(SubmissionCountRow[] submissions, ResubmissionRow[] resubmissions) => new(
        [],
        new RegistrationTimingRow { BeforeFinalWeek = 10, InFinalWeek = 20, AddedAfterDeadline = 30, FromALateSubmission = 40 },
        [
            new PackagingCounts(Large.PackagingPeriods[0], [], new PackagingTimingRow
            {
                BeforeFinalWeek = 50, InFinalWeek = 60, AddedAfterDeadline = 70, FromALateSubmission = 80
            })
        ],
        submissions,
        resubmissions,
        []);

    private static SubmissionCountRow Submissions(bool isRegistration, string status, string firstAccepted, int count) =>
        new() { IsRegistration = isRegistration, Status = status, FirstAccepted = firstAccepted, Submissions = count };

    private static ResubmissionRow Resubmission(bool isRegistration, int year, int month, int files) =>
        new() { IsRegistration = isRegistration, Year = year, Month = month, Files = files };
}
