namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed class ParentRow
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? ReferenceNumber { get; init; }
    public bool IsDeleted { get; init; }
    public bool IsSubsidiary { get; init; }
    public DateTime RelationFromDate { get; init; }
    public DateTime? RelationToDate { get; init; }
}
