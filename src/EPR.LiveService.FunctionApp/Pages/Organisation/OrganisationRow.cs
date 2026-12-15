namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed class OrganisationRow
{
    public int Id { get; init; }
    public Guid ExternalId { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? CompaniesHouseNumber { get; init; }
    public bool IsComplianceScheme { get; init; }
    public bool IsDeleted { get; init; }
    public string? SubBuildingName { get; init; }
    public string? BuildingName { get; init; }
    public string? BuildingNumber { get; init; }
    public string? Street { get; init; }
    public string? Locality { get; init; }
    public string? DependentLocality { get; init; }
    public string? Town { get; init; }
    public string? County { get; init; }
    public string? Postcode { get; init; }
    public string? Country { get; init; }
    public string? OrganisationType { get; init; }
    public string? Nation { get; init; }
}
