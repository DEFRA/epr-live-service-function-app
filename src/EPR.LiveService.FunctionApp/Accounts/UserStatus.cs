namespace EPR.LiveService.FunctionApp.Accounts;

/// <summary>
/// Our own label for a person. It isn't stored anywhere: see docs/glossary.md.
/// </summary>
public enum UserStatus
{
    Active,
    Invited,
    Removed,
    RemovedByRegulator,
    OrganisationDeleted,
    Other
}

/// <summary>
/// The facts that decide a person's status. The counts are of enrolments on their
/// connection to the organisation. "Live" means not soft-deleted.
/// </summary>
public sealed record UserStatusFacts(
    bool OrganisationIsDeleted,
    bool PersonIsDeleted,
    bool? UserIsDeleted,
    bool ConnectionIsDeleted,
    int EnrolmentCount,
    int LiveEnrolmentCount,
    int LiveInvitedEnrolmentCount)
{
    /// <summary>
    /// The raw values, for showing when the status is Other.
    /// </summary>
    public string Describe() =>
        $"Deleted flags: organisation {YesNo(OrganisationIsDeleted)}, person {YesNo(PersonIsDeleted)}, "
        + $"user {(UserIsDeleted is null ? "not found" : YesNo(UserIsDeleted.Value))}, "
        + $"connection {YesNo(ConnectionIsDeleted)}. "
        + $"Enrolments: {EnrolmentCount}, of which {LiveEnrolmentCount} not deleted.";

    private static string YesNo(bool value) => value ? "yes" : "no";
}

public static class UserStatuses
{
    /// <summary>
    /// The first matching rule wins, so the order matters.
    /// </summary>
    public static UserStatus Decide(UserStatusFacts facts)
    {
        if (facts.PersonIsDeleted && facts.OrganisationIsDeleted)
        {
            return UserStatus.OrganisationDeleted;
        }

        // A regulator removing an approved person soft-deletes the person, but not their user.
        if (facts.PersonIsDeleted && facts.UserIsDeleted == false)
        {
            return UserStatus.RemovedByRegulator;
        }

        if (facts.PersonIsDeleted || facts.ConnectionIsDeleted)
        {
            return UserStatus.Other;
        }

        // A normal removal hard-deletes the enrolments and leaves everything else.
        if (facts.EnrolmentCount == 0)
        {
            return UserStatus.Removed;
        }

        if (facts.LiveEnrolmentCount == 0)
        {
            return UserStatus.Other;
        }

        return facts.LiveInvitedEnrolmentCount == facts.LiveEnrolmentCount
            ? UserStatus.Invited
            : UserStatus.Active;
    }

    public static string DisplayName(this UserStatus status) => status switch
    {
        UserStatus.RemovedByRegulator => "Removed by regulator",
        UserStatus.OrganisationDeleted => "Organisation deleted",
        _ => status.ToString()
    };

    public static bool HasLeft(this UserStatus status) =>
        status is UserStatus.Removed or UserStatus.RemovedByRegulator or UserStatus.OrganisationDeleted;
}
