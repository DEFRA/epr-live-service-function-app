using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

public sealed record TimelinePerson(
    int PersonId,
    Guid ExternalId,
    int? UserInternalId,
    IReadOnlyList<int> ConnectionIds,
    string Name,
    UserStatus Status)
{
    public static IReadOnlyList<TimelinePerson> Build(bool organisationIsDeleted, IEnumerable<PersonRow> rows) =>
        rows.GroupBy(row => row.PersonId).Select(group =>
        {
            var person = group.First();
            var enrolments = group.Where(row => row.EnrolmentId is not null).ToArray();
            var live = enrolments.Where(row => row.EnrolmentIsDeleted == false).ToArray();

            var status = UserStatuses.Decide(new UserStatusFacts(
                organisationIsDeleted,
                person.PersonIsDeleted,
                person.UserIsDeleted,
                person.ConnectionIsDeleted,
                enrolments.Length,
                live.Length,
                live.Count(row => row.EnrolmentStatusId == EnrolmentStatusIds.Invited)));

            return new TimelinePerson(
                person.PersonId,
                person.PersonExternalId,
                person.UserInternalId,
                group.Select(row => row.ConnectionId).Distinct().ToArray(),
                PersonNames.FullOrEmail(person.FirstName, person.LastName, person.Email),
                status);
        }).ToArray();
}
