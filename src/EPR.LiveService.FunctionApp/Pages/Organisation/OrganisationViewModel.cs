using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed class OrganisationViewModel
{
    private const string CompaniesHouseUrl =
        "https://find-and-update.company-information.service.gov.uk/company/";

    public required string Name { get; init; }
    public required string ReferenceNumber { get; init; }
    public required Guid ExternalId { get; init; }
    public required string Address { get; init; }
    public string? CompaniesHouseNumber { get; init; }
    public string? OrganisationType { get; init; }
    public string? Nation { get; init; }
    public required bool IsComplianceScheme { get; init; }
    public required bool IsDeleted { get; init; }
    public required string TimelineLink { get; init; }
    public required string SubmissionsLink { get; init; }
    public required IReadOnlyList<PersonViewModel> People { get; init; }
    public required ReportingViewModel Reporting { get; init; }
    public required IReadOnlyList<SchemeViewModel> Schemes { get; init; }
    public required IReadOnlyList<ParentViewModel> Parents { get; init; }
    public required int CurrentSubsidiaries { get; init; }
    public required int EndedSubsidiaries { get; init; }
    public required string SubsidiariesLink { get; init; }

    public string? CompaniesHouseLink => string.IsNullOrWhiteSpace(CompaniesHouseNumber)
        ? null
        : CompaniesHouseUrl + Uri.EscapeDataString(CompaniesHouseNumber.Trim());

    public bool HasCurrentParent => Parents.Any(parent => parent.To is null);

    public bool HasApprovedPerson => People.Any(person => person.IsCurrentApprovedPerson);

    public static OrganisationViewModel Build(
        OrganisationRow organisation,
        IEnumerable<PersonRow> people,
        OrganisationRelationships relationships,
        Guid? highlightedPerson) => new()
    {
        Name = organisation.Name,
        ReferenceNumber = organisation.ReferenceNumber,
        ExternalId = organisation.ExternalId,
        Address = FormatAddress(organisation),
        CompaniesHouseNumber = organisation.CompaniesHouseNumber,
        OrganisationType = organisation.OrganisationType,
        Nation = organisation.Nation,
        IsComplianceScheme = organisation.IsComplianceScheme,
        IsDeleted = organisation.IsDeleted,
        TimelineLink = PageLinks.Timeline(organisation.ReferenceNumber),
        SubmissionsLink = PageLinks.Submissions(organisation.ReferenceNumber),
        Reporting = ReportingViewModel.Build(organisation.Id, relationships.Parents, relationships.Memberships),
        Schemes = relationships.Schemes
            .Select(scheme => new SchemeViewModel(
                scheme.Name,
                scheme.Nation,
                scheme.IsDeleted,
                scheme.CurrentMembers,
                PageLinks.Members(organisation.ReferenceNumber, scheme.ExternalId)))
            .ToArray(),
        Parents = relationships.Parents.Select(ParentViewModel.Build).ToArray(),
        CurrentSubsidiaries = relationships.SubsidiaryCounts.CurrentCount,
        EndedSubsidiaries = relationships.SubsidiaryCounts.EndedCount,
        SubsidiariesLink = PageLinks.Subsidiaries(organisation.ReferenceNumber),
        People = people
            .GroupBy(row => row.ConnectionId)
            .Select(rows => PersonViewModel.Build(organisation, rows.ToArray(), highlightedPerson))
            .OrderBy(person => person.SortOrder)
            .ThenBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray()
    };

    private static string FormatAddress(OrganisationRow row) => string.Join(", ", new[]
    {
        row.SubBuildingName,
        row.BuildingName,
        $"{row.BuildingNumber} {row.Street}",
        row.DependentLocality,
        row.Locality,
        row.Town,
        row.County,
        row.Postcode,
        row.Country
    }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));
}

public sealed class PersonViewModel
{
    private const int NoRoleSortOrder = 5;

    public required Guid ExternalId { get; init; }
    public required string Name { get; init; }
    public required string Email { get; init; }
    public required UserStatus Status { get; init; }
    public required string RawFlags { get; init; }
    public required IReadOnlyList<RoleViewModel> Roles { get; init; }
    public required bool IsHighlighted { get; init; }
    public required string TimelineLink { get; init; }
    public required bool IsCurrentApprovedPerson { get; init; }

    public string DisplayName => Name.Length > 0 ? Name : Email;
    public string StatusName => Status.DisplayName();
    public bool HasLeft => Status.HasLeft();
    public bool IsOther => Status == UserStatus.Other;
    public string? InvitationLink => Status == UserStatus.Invited ? PageLinks.InvitationDetails(Email) : null;

    // People who still have a role come first, in order of role.
    public int SortOrder =>
        Roles.Where(role => !role.HasEnded).Select(role => role.SortOrder).DefaultIfEmpty(NoRoleSortOrder).Min();

    public static PersonViewModel Build(
        OrganisationRow organisation,
        IReadOnlyList<PersonRow> rows,
        Guid? highlightedPerson)
    {
        var person = rows[0];
        var enrolments = rows.Where(row => row.EnrolmentId is not null).ToArray();
        var live = enrolments.Where(row => row.EnrolmentIsDeleted == false).ToArray();

        var facts = new UserStatusFacts(
            organisation.IsDeleted,
            person.PersonIsDeleted,
            person.UserIsDeleted,
            person.ConnectionIsDeleted,
            enrolments.Length,
            live.Length,
            live.Count(row => row.EnrolmentStatusId == EnrolmentStatusIds.Invited));
        var status = UserStatuses.Decide(facts);

        // Someone who has left keeps only soft-deleted enrolments, which say what they used to be.
        var shown = live.Length > 0 ? live : enrolments;

        return new PersonViewModel
        {
            ExternalId = person.PersonExternalId,
            Name = PersonNames.Full(person.FirstName, person.LastName),
            Email = person.Email,
            Status = status,
            RawFlags = facts.Describe(),
            IsHighlighted = person.PersonExternalId == highlightedPerson,
            TimelineLink = PageLinks.Timeline(organisation.ReferenceNumber, person.PersonExternalId),
            IsCurrentApprovedPerson = status == UserStatus.Active && live.Any(row =>
                ServiceRoleIds.IsApprovedPerson(row.ServiceRoleId ?? 0)
                && row.EnrolmentStatusId is EnrolmentStatusIds.Enrolled
                    or EnrolmentStatusIds.Pending
                    or EnrolmentStatusIds.Approved),
            Roles = shown
                .Select(row => RoleViewModel.Build(row, hasEnded: live.Length == 0 || status.HasLeft()))
                .Distinct()
                .OrderBy(role => role.SortOrder)
                .ToArray()
        };
    }
}

public sealed record RoleViewModel(string Name, string EnrolmentStatus, int SortOrder, bool HasEnded)
{
    public static RoleViewModel Build(PersonRow row, bool hasEnded)
    {
        var roleId = row.ServiceRoleId ?? 0;

        // Admin and basic users share a service role. Their person role tells them apart.
        var isAdmin = roleId == ServiceRoleIds.PackagingBasicUser && row.PersonRoleId == PersonRoleIds.Admin;
        var name = isAdmin ? "admin user" : ServiceRoleIds.Name(roleId);

        var sortOrder = roleId switch
        {
            _ when ServiceRoleIds.IsApprovedPerson(roleId) => 1,
            _ when ServiceRoleIds.IsDelegatedPerson(roleId) => 2,
            _ when isAdmin => 3,
            _ => 4
        };

        return new RoleViewModel(
            char.ToUpperInvariant(name[0]) + name[1..],
            EnrolmentStatusIds.Name(row.EnrolmentStatusId),
            sortOrder,
            hasEnded);
    }
}
