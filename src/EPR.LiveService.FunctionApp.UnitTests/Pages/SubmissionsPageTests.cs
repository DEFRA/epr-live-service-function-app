using System.Globalization;
using System.Net;
using EPR.LiveService.FunctionApp.Pages.Submissions;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class SubmissionsPageTests
{
    private static readonly OrganisationRow Producer = new() { Name = "Producer <Ltd>", ReferenceNumber = "100123" };

    [TestMethod]
    public async Task Run_WithAnUnknownReference_ShouldReturnNotFound() =>
        (await Run(new FakePageSql<SubmissionsPage>().Returns<OrganisationRow>("organisation.sql")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

    [TestMethod]
    public async Task Run_WithAnInvalidDate_ShouldReturnBadRequest() =>
        (await Run(Sql([], []), "31/03/2026")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [TestMethod]
    public async Task Run_WithTooManyFiles_ShouldReturnBadRequest() =>
        (await Run(new FakePageSql<SubmissionsPage>().Returns("organisation.sql", Producer).HasTooManyRows("files.sql")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [TestMethod]
    public async Task Run_WithNoFiles_ShouldSaySoAndNotLookForEvents()
    {
        var sql = Sql([], []);

        var response = await Run(sql);

        response.Headers.GetValues("Cache-Control").Should().Equal("no-store");
        response.ReadBodyAsString().Should().Contain("No submitted files include this organisation.");
        sql.Parameters.Should().NotContainKey("events.sql");
    }

    [TestMethod]
    public async Task Run_ShouldEscapeValuesAndShowTheCode()
    {
        var body = (await Run(Sql(
            [File("f1", "s1", registration: true, code: "13", meaning: "Resigned <x>", senderName: "Scheme & Co")],
            [Submitted("s1", "f1", "2026-01-01"), Decided("s1", "f1", "2026-01-02", "Rejected", comments: "Wrong <b>")])))
            .ReadBodyAsString();

        body.Should().Contain("Producer &lt;Ltd&gt;")
            .And.Contain("Scheme &amp; Co")
            .And.Contain("13: Resigned &lt;x&gt;")
            .And.Contain("Wrong &lt;b&gt;")
            .And.Contain("No accepted file");
    }

    [TestMethod]
    public async Task Run_ForAnOperator_ShouldLinkToSubmissionEvents()
    {
        var sql = new FakePageSql<SubmissionsPage>()
            .Returns("organisation.sql", new OrganisationRow { Name = "Operator", ReferenceNumber = "100123", IsComplianceScheme = true })
            .Returns<FileRow>("files.sql");

        (await Run(sql)).ReadBodyAsString().Should().Contain("/api/query/submission_events#ReferenceNumber=100123");
    }

    [TestMethod]
    public void Build_ShouldChooseTheLatestAcceptedFileByDecisionDate()
    {
        var period = Single(
            [File("f1", "s1"), File("f2", "s1")],
            [
                Submitted("s1", "f1", "2026-01-01"), Submitted("s1", "f2", "2026-01-02"),
                Decided("s1", "f2", "2026-01-03"), Decided("s1", "f1", "2026-01-04")
            ]);

        period.LatestAccepted.Should().ContainSingle().Which.FileId.Should().Be("f1");
        period.Notices.Should().ContainSingle().Which.Should().Contain("different accepted file last").And.Contain("f2");
    }

    [TestMethod]
    public void Build_WithTwoSenders_ShouldNotCompareOneSendersFilesWithAnothers()
    {
        var period = Single(
            [File("a1", "s1", sender: "100200"), File("b1", "s2", sender: "100300")],
            [
                Submitted("s1", "a1", "2026-01-01"), Decided("s1", "a1", "2026-03-01"),
                Submitted("s2", "b1", "2026-02-01"), Decided("s2", "b1", "2026-02-02")
            ]);

        period.LatestAccepted.Select(file => file.FileId).Should().Equal("a1", "b1");
        period.Notices.Should().NotContain(notice => notice.Contains("different accepted file last"));
    }

    [TestMethod]
    public void Build_WithADate_ShouldIgnoreLaterEvents()
    {
        FileRow[] files = [File("f1", "s1", sender: "100200"), File("f2", "s2", sender: "100300")];
        EventRow[] events =
        [
            Submitted("s1", "f1", "2026-01-01"), Decided("s1", "f1", "2026-01-02"),
            Submitted("s2", "f2", "2026-02-01"), Decided("s2", "f2", "2026-03-01T23:59:00")
        ];

        Single(files, events).LatestAccepted.Select(file => file.FileId).Should().Equal("f2", "f1");
        Single(files, events, "2026-03-01").LatestAccepted.Select(file => file.FileId).Should().Equal("f2", "f1");

        var pending = Single(files, events, "2026-02-28");
        pending.LatestAccepted.Select(file => file.FileId).Should().Equal("f1");
        pending.Files.Should().HaveCount(2);

        Single(files, events, "2026-01-31").Files.Select(file => file.FileId).Should().Equal("f1");
    }

    [TestMethod]
    public void Build_WithADate_ShouldStillShowAFileWithNoSubmittedEvent() =>
        Single([File("f1", "s1")], [], "2026-01-01").Files
            .Should().ContainSingle().Which.SubmittedText.Should().Be("Not recorded");

    [TestMethod]
    public async Task Run_WithADate_ShouldSayWhenItCannotBeAppliedToAFile()
    {
        const string Warning = "It may have been submitted after the date you chose.";
        var sql = Sql([File("f1", "s1")], []);

        (await Run(sql, "2026-01-01")).ReadBodyAsString().Should().Contain(Warning);
        (await Run(sql)).ReadBodyAsString().Should().NotContain(Warning);
    }

    [TestMethod]
    public void Build_WhenEventsHaveTheSameTime_ShouldNotDependOnTheirOrder()
    {
        FileRow[] files = [File("f1", "s1", registration: true), File("f2", "s1", registration: true)];
        EventRow[] events =
        [
            Submitted("s1", "f1", "2026-01-01"), Submitted("s1", "f2", "2026-01-01"),
            Decided("s1", null, "2026-01-02", registration: true)
        ];

        Single(files, events).LatestAccepted.Single().FileId.Should().Be("f2");
        Single(files, [.. events.Reverse()]).LatestAccepted.Single().FileId.Should().Be("f2");
    }

    [TestMethod]
    public void Build_WhenADecisionHasNoFileId_ShouldMatchTheLastFileSubmittedBeforeIt()
    {
        var period = Single(
            [File("f1", "s1", registration: true), File("f2", "s1", registration: true), File("f3", "s1", registration: true)],
            [
                Submitted("s1", "f1", "2026-01-01"), Submitted("s1", "F2", "2026-01-02"),
                Decided("s1", null, "2026-01-03", registration: true), Submitted("s1", "f3", "2026-01-04")
            ]);

        var accepted = period.LatestAccepted.Should().ContainSingle().Subject;
        accepted.FileId.Should().Be("f2");
        accepted.Decisions.Should().ContainSingle().Which.Should().Match<DecisionViewModel>(
            decision => decision.Name == "Granted" && decision.FileIsWorkedOut);
    }

    [TestMethod]
    public void Build_WhenADecisionHasNoFileBeforeIt_ShouldNotGuess()
    {
        var period = Single(
            [File("f1", "s1", registration: true)],
            [Decided("s1", null, "2026-01-01", registration: true), Submitted("s1", "f1", "2026-01-02")]);

        period.LatestAccepted.Should().BeEmpty();
        period.Notices.Should().ContainSingle().Which.Should().Contain("Granted on 1 January 2026").And.Contain("can't tell");
    }

    [TestMethod]
    public void Build_WhenARegistrationIsCancelled_ShouldCancelEveryFileInIt()
    {
        FileRow[] files = [File("f1", "s1", registration: true), File("f2", "s1", registration: true)];
        EventRow[] events =
        [
            Submitted("s1", "f1", "2026-01-01"), Decided("s1", "f1", "2026-01-02", registration: true),
            Submitted("s1", "f2", "2026-01-03"), Decided("s1", null, "2026-06-01", "Cancelled", registration: true)
        ];

        Single(files, events).LatestAccepted.Should().BeEmpty();
        Single(files, events, "2026-03-01").LatestAccepted.Should().ContainSingle();
    }

    [TestMethod]
    public void Build_WhenALaterDecisionReplacesAnAcceptance_ShouldNotBeAccepted() =>
        Single(
            [File("f1", "s1")],
            [Submitted("s1", "f1", "2026-01-01"), Decided("s1", "f1", "2026-01-02"), Decided("s1", "f1", "2026-01-03", "Rejected")])
            .LatestAccepted.Should().BeEmpty();

    [TestMethod]
    public void Build_WhenALaterAcceptedFileLeavesTheOrganisationOut_ShouldSaySo()
    {
        var period = Single(
            [File("f1", "s1")],
            [
                Submitted("s1", "f1", "2026-01-01"), Decided("s1", "f1", "2026-01-02"),
                Submitted("s1", "without", "2026-02-01"), Decided("s1", "without", "2026-02-02")
            ]);

        period.LatestAccepted.Should().ContainSingle();
        period.Notices.Should().ContainSingle().Which.Should().Contain("2 February 2026").And.Contain("doesn't include");
    }

    [TestMethod]
    public void Build_ShouldTreatEachSchemeAnOperatorRunsAsASender()
    {
        var period = Single(
            [File("f1", "s1", scheme: "England"), File("f2", "s2", scheme: "Wales")],
            [
                Submitted("s1", "f1", "2026-01-01"), Decided("s1", "f1", "2026-01-02"),
                Submitted("s2", "f2", "2026-01-01"), Decided("s2", "f2", "2026-01-03")
            ]);

        period.LatestAccepted.Select(file => file.Scheme).Should().Equal("Wales", "England");
        period.Notices.Should().Contain("2 senders have an accepted file for this period.");
    }

    [TestMethod]
    public void Build_ShouldShowHowTheOrganisationAppearsInTheFile()
    {
        var files = Build(
            [
                File("subsidiary", "s1", under: "100999", isOwn: false, isSubsidiary: true),
                File("parent", "s2", isOwn: false),
                File("mistake", "s3", sender: "100777", isOperator: false),
                File("own", "s4", sender: "100123", isOperator: false)
            ],
            []).PackagingData.Single().Files.ToDictionary(file => file.FileId);

        files["subsidiary"].ReportedUnder.Should().ContainSingle().Which.ReferenceNumber.Should().Be("100999");
        files["subsidiary"].OnlySubsidiariesListed.Should().BeFalse();
        files["parent"].OnlySubsidiariesListed.Should().BeTrue();
        files["mistake"].SenderIsUnexpected.Should().BeTrue();
        files["own"].SenderIsUnexpected.Should().BeFalse();
        files["own"].SentByOrganisation.Should().BeTrue();
    }

    [TestMethod]
    public void Build_ShouldSortPeriodsAndListFilesWithoutDetails()
    {
        var model = Build(
            [
                File("f1", "s1", period: "January to June 2024"),
                File("f2", "s2", period: "July to December 25"),
                File("f3", "s3", period: null),
                new FileRow { FileName = "orphan", ReportedUnder = "100123", IsOwnRow = true }
            ],
            []);

        model.PackagingData.Select(period => period.Name).Should().Equal(
            "July to December 25", "January to June 2024", "No period recorded");
        model.FilesWithoutDetails.Should().Equal("orphan");
    }

    [TestMethod]
    public async Task Run_ShouldShowTheBlobNameWithACopyButton()
    {
        var body = (await Run(Sql([File("f1", "s1", blobName: "a<b>.csv"), File("f2", "s2")], []))).ReadBodyAsString();

        body.Should().Contain("Blob: a&lt;b&gt;.csv")
            .And.Contain("data-copy-value=\"a&lt;b&gt;.csv\"")
            .And.Contain("File ID: f2");
    }

    [TestMethod]
    public void Build_ShouldNameTheOtherAcceptedFileByItsBlobName()
    {
        var period = Single(
            [File("f1", "s1", blobName: "first.csv"), File("f2", "s1", blobName: "second.csv")],
            [
                Submitted("s1", "f1", "2026-01-01"), Submitted("s1", "f2", "2026-01-02"),
                Decided("s1", "f2", "2026-01-03"), Decided("s1", "f1", "2026-01-04")
            ]);

        period.Notices.Should().ContainSingle().Which.Should().Contain("second.csv");
    }

    private static Task<HttpResponseData> Run(FakePageSql<SubmissionsPage> sql, string? on = null) =>
        new SubmissionsPage(sql).Run(
            TestHttpRequestData.Get("/api/organisations/100123/submissions", on is null ? null : new Dictionary<string, string> { ["on"] = on }),
            "100123");

    private static FakePageSql<SubmissionsPage> Sql(FileRow[] files, EventRow[] events) =>
        new FakePageSql<SubmissionsPage>()
            .Returns("organisation.sql", Producer).Returns("files.sql", files).Returns("events.sql", events);

    private static SubmissionsViewModel Build(FileRow[] files, EventRow[] events, string? on = null) =>
        SubmissionsViewModel.Build(
            Producer, files, events, on is null ? null : DateOnly.Parse(on, CultureInfo.InvariantCulture));

    private static PeriodViewModel Single(FileRow[] files, EventRow[] events, string? on = null)
    {
        var model = Build(files, events, on);
        return model.Registrations.Concat(model.PackagingData).Should().ContainSingle().Subject;
    }

    private static FileRow File(
        string fileId, string submissionId, bool registration = false, string sender = "100200", bool isOperator = true,
        string senderName = "Sender Ltd", string? scheme = null, string under = "100123", bool isOwn = true,
        bool isSubsidiary = false, string? period = "January to June 2025", string? code = null, string? meaning = null,
        string? blobName = null) => new()
    {
        FileName = fileId,
        FileId = fileId,
        BlobName = blobName,
        SubmissionId = submissionId,
        IsRegistration = registration,
        ReportedUnder = under,
        IsOwnRow = isOwn,
        IsSubsidiaryRow = isSubsidiary,
        Code = code,
        CodeMeaning = meaning,
        SubmissionPeriod = period,
        SenderExternalId = sender,
        SenderReferenceNumber = sender,
        SenderName = senderName,
        SenderIsOperator = isOperator,
        SchemeExternalId = scheme,
        SchemeName = scheme
    };

    private static EventRow Submitted(string submissionId, string fileId, string on) => Event("Submitted", submissionId, fileId, on);

    private static EventRow Decided(
        string submissionId, string? fileId, string on, string decision = "Accepted", bool registration = false, string? comments = null) =>
        Event(registration ? "RegulatorRegistrationDecision" : "RegulatorPoMDecision", submissionId, fileId, on, decision, comments);

    private static EventRow Event(
        string type, string submissionId, string? fileId, string on, string? decision = null, string? comments = null) => new()
    {
        SubmissionEventId = $"{type}-{submissionId}-{fileId}",
        Type = type,
        SubmissionId = submissionId,
        FileId = fileId,
        Decision = decision,
        Comments = comments,
        CreatedOn = DateTimeOffset.Parse(on, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)
    };
}
