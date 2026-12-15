namespace EPR.LiveService.FunctionApp.Pages.Organisation;

/// <summary>
/// One enrolment. The enrolment columns are null for someone who has none.
/// </summary>
public sealed class PersonRow
{
    public int ConnectionId { get; init; }
    public int PersonRoleId { get; init; }
    public bool ConnectionIsDeleted { get; init; }
    public Guid PersonExternalId { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public bool PersonIsDeleted { get; init; }
    public bool? UserIsDeleted { get; init; }
    public int? EnrolmentId { get; init; }
    public int? ServiceRoleId { get; init; }
    public int? EnrolmentStatusId { get; init; }
    public bool? EnrolmentIsDeleted { get; init; }
}
