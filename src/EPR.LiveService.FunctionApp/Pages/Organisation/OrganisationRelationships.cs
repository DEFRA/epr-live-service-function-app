namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed record OrganisationRelationships(
    IReadOnlyList<ParentRow> Parents,
    SubsidiaryCountsRow SubsidiaryCounts,
    IReadOnlyList<SchemeMembershipRow> Memberships,
    IReadOnlyList<SchemeRow> Schemes);

public sealed record SchemeViewModel(string Name, string? Nation, bool IsDeleted, int CurrentMembers, string MembersLink);
