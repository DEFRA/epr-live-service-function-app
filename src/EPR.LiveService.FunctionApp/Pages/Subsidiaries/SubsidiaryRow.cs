namespace EPR.LiveService.FunctionApp.Pages.Subsidiaries;

/// <summary>
/// One relationship. A subsidiary that left and came back has several.
/// </summary>
public sealed class SubsidiaryRow
{
    public string Name { get; init; } = string.Empty;
    public string? ReferenceNumber { get; init; }
    public string? CompaniesHouseNumber { get; init; }
    public bool IsDeleted { get; init; }
    public bool HasPeople { get; init; }
    public DateTime RelationFromDate { get; init; }
    public DateTime? RelationToDate { get; init; }
    public string? RelationExpiryReason { get; init; }
    public string? LeaverReason { get; init; }
    public string? OrganisationChangeReason { get; init; }
    public Guid? AddedBySignInId { get; init; }
    public int LastChangedByUserId { get; init; }
}
