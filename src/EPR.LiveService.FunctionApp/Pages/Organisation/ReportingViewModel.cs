using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Organisation;

/// <summary>
/// Who the accounts database says reports for an organisation. It can't say who sent a submission.
/// </summary>
public sealed class ReportingViewModel
{
    public required IReadOnlyList<ReporterViewModel> Now { get; init; }
    public required IReadOnlyList<MembershipViewModel> Memberships { get; init; }

    public static ReportingViewModel Build(
        int organisationId,
        IReadOnlyList<ParentRow> parents,
        IReadOnlyList<SchemeMembershipRow> memberships)
    {
        var current = memberships.Where(row => row.EndedOn is null).ToArray();

        // An organisation can be in a scheme and also have a parent in a different one, so show both.
        var itself = current
            .Where(row => row.MemberId == organisationId)
            .Select(row => new ReporterViewModel(null, MembershipViewModel.Build(organisationId, row)));
        var throughParents = parents
            .Where(parent => parent.RelationToDate is null)
            .SelectMany(parent => current
                .Where(row => row.MemberId == parent.Id)
                .Select(row => MembershipViewModel.Build(organisationId, row))
                .DefaultIfEmpty()
                .Select(membership => new ReporterViewModel(ParentViewModel.Build(parent), membership)));

        return new ReportingViewModel
        {
            Now = itself.Concat(throughParents).ToArray(),
            Memberships = memberships.Select(row => MembershipViewModel.Build(organisationId, row)).ToArray()
        };
    }
}

/// <summary>
/// The parent is null when the organisation is a scheme member itself. The membership is
/// null when the parent isn't in a scheme.
/// </summary>
public sealed record ReporterViewModel(ParentViewModel? Parent, MembershipViewModel? Membership);

public sealed record MembershipViewModel(
    string? ParentName,
    string? ParentLink,
    string SchemeName,
    string OperatorName,
    string? OperatorLink,
    string From,
    string? To,
    string RemovalReason)
{
    public static MembershipViewModel Build(int organisationId, SchemeMembershipRow row)
    {
        var isParent = row.MemberId != organisationId;
        return new MembershipViewModel(
            isParent ? row.MemberName : null,
            isParent ? LinkTo(row.MemberReferenceNumber) : null,
            row.SchemeName,
            row.OperatorName,
            LinkTo(row.OperatorReferenceNumber),
            PageDates.Format(row.JoinedOn),
            row.EndedOn is { } ended ? PageDates.Format(ended) : null,
            RemovalReasons.Describe(row.RemovalReason, row.RemovalDetails));
    }

    private static string? LinkTo(string? reference) => reference is null ? null : PageLinks.Organisation(reference);
}
