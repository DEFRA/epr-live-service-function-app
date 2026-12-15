namespace EPR.LiveService.FunctionApp.Pages.Organisation;

/// <summary>
/// One membership, of the organisation itself or of one of its parents.
/// </summary>
public sealed class SchemeMembershipRow
{
    public int MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string? MemberReferenceNumber { get; init; }
    public string SchemeName { get; init; } = string.Empty;
    public string OperatorName { get; init; } = string.Empty;
    public string? OperatorReferenceNumber { get; init; }
    public DateTimeOffset JoinedOn { get; init; }
    public DateTimeOffset? EndedOn { get; init; }
    public string? RemovalReason { get; init; }
    public string? RemovalDetails { get; init; }
}
