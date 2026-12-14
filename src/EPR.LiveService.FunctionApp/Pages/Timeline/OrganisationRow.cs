namespace EPR.LiveService.FunctionApp.Pages.Timeline;

public sealed class OrganisationRow
{
    public int Id { get; init; }
    public Guid ExternalId { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsDeleted { get; init; }
    public DateTimeOffset LastUpdatedOn { get; init; }
}
