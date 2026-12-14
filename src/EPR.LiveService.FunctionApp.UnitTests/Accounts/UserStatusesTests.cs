using EPR.LiveService.FunctionApp.Accounts;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Accounts;

[TestClass]
public class UserStatusesTests
{
    private static readonly UserStatusFacts ActivePerson = new(false, false, false, false, 1, 1, 0);

    [TestMethod]
    public void Decide_WithALiveEnrolment_ShouldBeActive() =>
        UserStatuses.Decide(ActivePerson).Should().Be(UserStatus.Active);

    [TestMethod]
    public void Decide_WithOnlyInvitedEnrolments_ShouldBeInvited() =>
        UserStatuses.Decide(ActivePerson with { LiveInvitedEnrolmentCount = 1 })
            .Should().Be(UserStatus.Invited);

    [TestMethod]
    public void Decide_WithAnInvitedAndAnotherLiveEnrolment_ShouldBeActive() =>
        UserStatuses.Decide(ActivePerson with { EnrolmentCount = 2, LiveEnrolmentCount = 2, LiveInvitedEnrolmentCount = 1 })
            .Should().Be(UserStatus.Active);

    [TestMethod]
    public void Decide_WithNoEnrolments_ShouldBeRemoved() =>
        UserStatuses.Decide(ActivePerson with { EnrolmentCount = 0, LiveEnrolmentCount = 0 })
            .Should().Be(UserStatus.Removed);

    [TestMethod]
    public void Decide_WithOnlyThePersonAndConnectionDeleted_ShouldBeRemovedByRegulator() =>
        UserStatuses.Decide(ActivePerson with { PersonIsDeleted = true, ConnectionIsDeleted = true, LiveEnrolmentCount = 0 })
            .Should().Be(UserStatus.RemovedByRegulator);

    [TestMethod]
    public void Decide_WithThePersonAndOrganisationDeleted_ShouldBeOrganisationDeleted() =>
        UserStatuses.Decide(new UserStatusFacts(true, true, true, true, 1, 0, 0))
            .Should().Be(UserStatus.OrganisationDeleted);

    [TestMethod]
    public void Decide_WithOnlySoftDeletedEnrolments_ShouldBeOther() =>
        UserStatuses.Decide(ActivePerson with { LiveEnrolmentCount = 0 }).Should().Be(UserStatus.Other);

    [TestMethod]
    public void Decide_WithADeletedConnectionAndALiveEnrolment_ShouldBeOther() =>
        UserStatuses.Decide(ActivePerson with { ConnectionIsDeleted = true }).Should().Be(UserStatus.Other);

    [TestMethod]
    [DataRow(true)]
    [DataRow(null)]
    public void Decide_WithADeletedPersonAndNoLiveUser_ShouldNotGuess(bool? userIsDeleted) =>
        UserStatuses.Decide(ActivePerson with { PersonIsDeleted = true, UserIsDeleted = userIsDeleted })
            .Should().Be(UserStatus.Other);

    [TestMethod]
    public void Describe_ShouldShowTheRawFlags() =>
        (ActivePerson with { UserIsDeleted = null, ConnectionIsDeleted = true }).Describe().Should().Be(
            "Deleted flags: organisation no, person no, user not found, connection yes. "
            + "Enrolments: 1, of which 1 not deleted.");
}
