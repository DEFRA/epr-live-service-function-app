namespace EPR.LiveService.FunctionApp.Pages.Members;

/// <summary>
/// One membership. A member that left and came back has several.
/// </summary>
public sealed class MemberRow
{
    public string Name { get; init; } = string.Empty;
    public string? ReferenceNumber { get; init; }
    public string? CompaniesHouseNumber { get; init; }
    public bool IsDeleted { get; init; }
    public string SchemeName { get; init; } = string.Empty;
    public DateTimeOffset JoinedOn { get; init; }
    public DateTimeOffset? EndedOn { get; init; }
    public string? RemovalReason { get; init; }
    public string? RemovalDetails { get; init; }
}
