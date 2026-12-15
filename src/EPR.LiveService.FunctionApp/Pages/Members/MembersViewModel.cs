using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Members;

public sealed class MembersViewModel
{
    public required string OrganisationName { get; init; }
    public required string ReferenceNumber { get; init; }
    public required string OrganisationLink { get; init; }
    public required string PageLink { get; init; }
    public Guid? Scheme { get; init; }
    public string? Term { get; init; }
    public string? Error { get; init; }
    public required IReadOnlyList<MemberViewModel> Current { get; init; }
    public required IReadOnlyList<MemberViewModel> Ended { get; init; }

    public static MembersViewModel Build(
        OrganisationRow organisation,
        Guid? scheme,
        string? term,
        IReadOnlyList<MemberRow> rows,
        string? error) => new()
    {
        OrganisationName = organisation.Name,
        ReferenceNumber = organisation.ReferenceNumber,
        OrganisationLink = PageLinks.Organisation(organisation.ReferenceNumber),
        PageLink = PageLinks.Members(organisation.ReferenceNumber),
        Scheme = scheme,
        Term = term,
        Error = error,
        Current = rows.Where(row => row.EndedOn is null).Select(MemberViewModel.Build).ToArray(),
        Ended = rows.Where(row => row.EndedOn is not null).Select(MemberViewModel.Build).ToArray()
    };
}

public sealed record MemberViewModel(
    string Name,
    string? ReferenceNumber,
    string? Link,
    string? CompaniesHouseNumber,
    bool IsDeleted,
    string SchemeName,
    string From,
    string? To,
    string RemovalReason)
{
    public static MemberViewModel Build(MemberRow row) => new(
        row.Name,
        row.ReferenceNumber,
        row.ReferenceNumber is null ? null : PageLinks.Organisation(row.ReferenceNumber),
        row.CompaniesHouseNumber,
        row.IsDeleted,
        row.SchemeName,
        PageDates.Format(row.JoinedOn),
        row.EndedOn is { } ended ? PageDates.Format(ended) : null,
        RemovalReasons.Describe(row.RemovalReason, row.RemovalDetails));
}
