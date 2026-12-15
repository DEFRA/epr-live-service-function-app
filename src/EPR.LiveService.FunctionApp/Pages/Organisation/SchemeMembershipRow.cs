namespace EPR.LiveService.FunctionApp.Pages.Organisation;

/// <summary>
/// One membership, of the organisation itself or of one of its parents.
/// </summary>
public sealed class SchemeMembershipRow
{
    public int MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string? MemberReferenceNumber { get; init; }
    public bool MemberIsDeleted { get; init; }
    public string SchemeName { get; init; } = string.Empty;
    public bool SchemeIsDeleted { get; init; }
    public string OperatorName { get; init; } = string.Empty;
    public string? OperatorReferenceNumber { get; init; }
    public bool OperatorIsDeleted { get; init; }
    public DateTimeOffset JoinedOn { get; init; }
    public DateTimeOffset? EndedOn { get; init; }

    /// <summary>
    /// When the organisation left this parent. Null for a current parent, or for the organisation itself.
    /// </summary>
    public DateTime? LeftParentOn { get; init; }

    public string? RemovalReason { get; init; }
    public string? RemovalDetails { get; init; }
}
