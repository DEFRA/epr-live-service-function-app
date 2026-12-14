using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.FindUser;

public sealed class PersonMatch
{
    public Guid ExternalId { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string OrganisationName { get; init; } = string.Empty;
    public string? ReferenceNumber { get; init; }
    public bool OrganisationIsDeleted { get; init; }
    public bool PersonIsDeleted { get; init; }
    public bool? UserIsDeleted { get; init; }
    public bool ConnectionIsDeleted { get; init; }
    public int EnrolmentCount { get; init; }
    public int LiveEnrolmentCount { get; init; }
    public int LiveInvitedEnrolmentCount { get; init; }

    public string Name => PersonNames.Full(FirstName, LastName);

    public UserStatus Status => UserStatuses.Decide(new UserStatusFacts(
        OrganisationIsDeleted, PersonIsDeleted, UserIsDeleted, ConnectionIsDeleted,
        EnrolmentCount, LiveEnrolmentCount, LiveInvitedEnrolmentCount));

    public string StatusName => Status.DisplayName();

    public bool HasLeft => Status.HasLeft();

    public string? Link => ReferenceNumber is null
        ? null
        : PageLinks.Organisation(ReferenceNumber, ExternalId);
}
