namespace EPR.LiveService.FunctionApp.Pages.FindOrganisation;

public sealed class OrganisationMatch
{
    public Guid ExternalId { get; init; }
    public string? ReferenceNumber { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? CompaniesHouseNumber { get; init; }
    public string? Nation { get; init; }
    public bool IsDeleted { get; init; }

    public string? Link => ReferenceNumber is null ? null : PageLinks.Organisation(ReferenceNumber);
}
