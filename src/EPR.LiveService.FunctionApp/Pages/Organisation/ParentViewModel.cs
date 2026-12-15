namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed record ParentViewModel(
    string Name,
    string? ReferenceNumber,
    string? Link,
    bool IsDeleted,
    bool IsSubsidiary,
    string From,
    string? To)
{
    public static ParentViewModel Build(ParentRow row) => new(
        row.Name,
        row.ReferenceNumber,
        row.ReferenceNumber is null ? null : PageLinks.Organisation(row.ReferenceNumber),
        row.IsDeleted,
        row.IsSubsidiary,
        PageDates.Format(row.RelationFromDate),
        row.RelationToDate is { } to ? PageDates.Format(to) : null);
}
