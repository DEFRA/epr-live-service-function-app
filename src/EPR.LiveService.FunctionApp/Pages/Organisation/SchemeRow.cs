namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed class SchemeRow
{
    public Guid ExternalId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Nation { get; init; }
    public bool IsDeleted { get; init; }
    public int CurrentMembers { get; init; }
}
