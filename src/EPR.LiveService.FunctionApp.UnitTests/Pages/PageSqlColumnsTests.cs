using System.Text.RegularExpressions;
using EPR.LiveService.FunctionApp.Pages;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using DashboardPages = EPR.LiveService.FunctionApp.Pages.Dashboard;
using FindOrganisationPages = EPR.LiveService.FunctionApp.Pages.FindOrganisation;
using FindUserPages = EPR.LiveService.FunctionApp.Pages.FindUser;
using MembersPages = EPR.LiveService.FunctionApp.Pages.Members;
using OrganisationPages = EPR.LiveService.FunctionApp.Pages.Organisation;
using SubmissionsPages = EPR.LiveService.FunctionApp.Pages.Submissions;
using SubsidiariesPages = EPR.LiveService.FunctionApp.Pages.Subsidiaries;
using TimelinePages = EPR.LiveService.FunctionApp.Pages.Timeline;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

/// <summary>
/// Dapper leaves a property at its default if no column matches it, so a mistyped
/// column would show wrong facts and no error.
/// </summary>
[TestClass]
public partial class PageSqlColumnsTests
{
    private const string PagesNamespace = "EPR.LiveService.FunctionApp.Pages.";

    private static readonly Dictionary<string, Type> RowModels = new()
    {
        ["Dashboard.Sql.payments.registration_windows.sql"] = typeof(DashboardPages.RegistrationWindowRow),
        ["Dashboard.Sql.synapse.latest_load.sql"] = typeof(DashboardPages.LatestLoadRow),
        ["Dashboard.Sql.synapse.missing_packaging.sql"] = typeof(DashboardPages.MissingPackagingRow),
        ["Dashboard.Sql.synapse.missing_registration.sql"] = typeof(DashboardPages.MissingRegistrationRow),
        ["Dashboard.Sql.synapse.never_registered.sql"] = typeof(DashboardPages.NeverRegisteredRow),
        ["Dashboard.Sql.synapse.recent_activity.sql"] = typeof(DashboardPages.ActivityRow),
        ["Dashboard.Sql.synapse.schemes.sql"] = typeof(DashboardPages.SchemeRow),
        ["Dashboard.Sql.synapse.packaging.sql"] = typeof(DashboardPages.PackagingCountRow),
        ["Dashboard.Sql.synapse.packaging_timing.sql"] = typeof(DashboardPages.PackagingTimingRow),
        ["Dashboard.Sql.synapse.registration_timing.sql"] = typeof(DashboardPages.RegistrationTimingRow),
        ["Dashboard.Sql.synapse.resubmissions.sql"] = typeof(DashboardPages.ResubmissionRow),
        ["Dashboard.Sql.synapse.submissions.sql"] = typeof(DashboardPages.SubmissionCountRow),
        ["Dashboard.Sql.synapse.registration.sql"] = typeof(DashboardPages.RegistrationCountRow),
        ["FindOrganisation.Sql.accounts.organisations.sql"] = typeof(FindOrganisationPages.OrganisationMatch),
        ["FindUser.Sql.accounts.people.sql"] = typeof(FindUserPages.PersonMatch),
        ["Members.Sql.accounts.members.sql"] = typeof(MembersPages.MemberRow),
        ["Members.Sql.accounts.organisation.sql"] = typeof(MembersPages.OrganisationRow),
        ["Organisation.Sql.accounts.scheme_memberships.sql"] = typeof(OrganisationPages.SchemeMembershipRow),
        ["Organisation.Sql.accounts.schemes.sql"] = typeof(OrganisationPages.SchemeRow),
        ["Organisation.Sql.accounts.organisation.sql"] = typeof(OrganisationPages.OrganisationRow),
        ["Organisation.Sql.accounts.parents.sql"] = typeof(OrganisationPages.ParentRow),
        ["Organisation.Sql.accounts.subsidiary_counts.sql"] = typeof(OrganisationPages.SubsidiaryCountsRow),
        ["Organisation.Sql.accounts.people.sql"] = typeof(OrganisationPages.PersonRow),
        ["Submissions.Sql.accounts.organisation.sql"] = typeof(SubmissionsPages.OrganisationRow),
        ["Submissions.Sql.synapse.events.sql"] = typeof(SubmissionsPages.EventRow),
        ["Submissions.Sql.synapse.files.sql"] = typeof(SubmissionsPages.FileRow),
        ["Subsidiaries.Sql.accounts.organisation.sql"] = typeof(SubsidiariesPages.OrganisationRow),
        ["Subsidiaries.Sql.accounts.subsidiaries.sql"] = typeof(SubsidiariesPages.SubsidiaryRow),
        ["Subsidiaries.Sql.accounts.users.sql"] = typeof(SubsidiariesPages.UserRow),
        ["Timeline.Sql.accounts.audit_events.sql"] = typeof(TimelinePages.AuditEventRow),
        ["Timeline.Sql.accounts.manual_deletions.sql"] = typeof(TimelinePages.ManualDeletionRow),
        ["Timeline.Sql.accounts.organisation.sql"] = typeof(TimelinePages.OrganisationRow),
        ["Timeline.Sql.accounts.people.sql"] = typeof(TimelinePages.PersonRow)
    };

    [TestMethod]
    public void EveryPageSqlFile_ShouldBeCheckedAgainstARowModel() =>
        typeof(PageLinks).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(PagesNamespace, StringComparison.Ordinal)
                && name.EndsWith(".sql", StringComparison.Ordinal))
            .Select(name => name[PagesNamespace.Length..])
            .Should().BeEquivalentTo(RowModels.Keys);

    [TestMethod]
    public void EveryPageSqlFile_ShouldReturnExactlyTheColumnsInItsRowModel()
    {
        foreach (var (file, rowModel) in RowModels)
        {
            var properties = rowModel.GetProperties()
                .Where(property => property.CanWrite)
                .Select(property => property.Name)
                .ToArray();
            var results = ResultColumns(Load(file));

            results.Should().NotBeEmpty(file);
            foreach (var columns in results)
            {
                columns.Should().BeEquivalentTo(properties, "{0} fills {1}", file, rowModel.Name);
            }
        }
    }

    /// <summary>
    /// The column names of each SELECT that returns rows. Subqueries and CTEs are
    /// skipped because they are inside brackets.
    /// </summary>
    private static string[][] ResultColumns(string sql)
    {
        var text = Comments().Replace(sql, string.Empty);
        string previous;
        do
        {
            previous = text;
            text = InnermostBrackets().Replace(text, " ");
        }
        while (text != previous);

        return ResultSelects().Matches(text)
            .Select(select => select.Groups["columns"].Value
                .Split(',')
                .Select(column => LastName().Match(column.Trim()).Value)
                .ToArray())
            .ToArray();
    }

    private static string Load(string file)
    {
        using var stream = typeof(PageLinks).Assembly.GetManifestResourceStream(PagesNamespace + file)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex("--.*")]
    private static partial Regex Comments();

    [GeneratedRegex(@"\([^()]*\)")]
    private static partial Regex InnermostBrackets();

    [GeneratedRegex(@"\bSELECT\b(\s+TOP\b)?(?<columns>.*?)(\bFROM\b|;)", RegexOptions.Singleline)]
    private static partial Regex ResultSelects();

    // The alias if there is one, otherwise the column's own name.
    [GeneratedRegex(@"\w+(?=\]?$)")]
    private static partial Regex LastName();
}
