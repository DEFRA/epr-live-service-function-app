using EPR.LiveService.FunctionApp.Accounts;

namespace EPR.LiveService.FunctionApp.Pages.Subsidiaries;

public sealed class SubsidiariesViewModel
{
    public required string OrganisationName { get; init; }
    public required string ReferenceNumber { get; init; }
    public required string OrganisationLink { get; init; }
    public required string PageLink { get; init; }
    public string? Term { get; init; }
    public string? Error { get; init; }
    public required IReadOnlyList<SubsidiaryViewModel> Current { get; init; }
    public required IReadOnlyList<SubsidiaryViewModel> Ended { get; init; }

    public static SubsidiariesViewModel Build(
        OrganisationRow organisation,
        string? term,
        IReadOnlyList<SubsidiaryRow> rows,
        IReadOnlyList<UserRow> users,
        string? error)
    {
        var subsidiaries = rows.Select(row => SubsidiaryViewModel.Build(row, users)).ToArray();
        return new SubsidiariesViewModel
        {
            OrganisationName = organisation.Name,
            ReferenceNumber = organisation.ReferenceNumber,
            OrganisationLink = PageLinks.Organisation(organisation.ReferenceNumber),
            PageLink = PageLinks.Subsidiaries(organisation.ReferenceNumber),
            Term = term,
            Error = error,
            Current = subsidiaries.Where(subsidiary => subsidiary.To is null).ToArray(),
            Ended = subsidiaries.Where(subsidiary => subsidiary.To is not null).ToArray()
        };
    }
}

public sealed class SubsidiaryViewModel
{
    private const string NotRecorded = "Not recorded";

    public required string Name { get; init; }
    public string? ReferenceNumber { get; init; }
    public string? Link { get; init; }
    public string? CompaniesHouseNumber { get; init; }
    public required bool IsDeleted { get; init; }
    public required bool HasPeople { get; init; }
    public required string From { get; init; }
    public string? To { get; init; }
    public required string AddedBy { get; init; }
    public required string LastChangedBy { get; init; }
    public required string EndReason { get; init; }

    public static SubsidiaryViewModel Build(SubsidiaryRow row, IReadOnlyList<UserRow> users) => new()
    {
        Name = row.Name,
        ReferenceNumber = row.ReferenceNumber,
        Link = row.ReferenceNumber is null ? null : PageLinks.Organisation(row.ReferenceNumber),
        CompaniesHouseNumber = row.CompaniesHouseNumber,
        IsDeleted = row.IsDeleted,
        HasPeople = row.HasPeople,
        From = PageDates.Format(row.RelationFromDate),
        To = row.RelationToDate is { } to ? PageDates.Format(to) : null,
        AddedBy = row.AddedBySignInId is not { } signInId || signInId == Guid.Empty
            ? NotRecorded
            : Describe(users.Where(user => user.SignInId == signInId).ToArray()) ?? $"Unknown user, sign-in ID {signInId}",
        LastChangedBy = Describe(users.Where(user => user.UserId == row.LastChangedByUserId).ToArray())
            ?? $"Unknown user, internal ID {row.LastChangedByUserId}",
        EndReason = DescribeReason(row)
    };

    private static string? Describe(IReadOnlyList<UserRow> rows)
    {
        if (rows.Count == 0)
        {
            return null;
        }

        var name = PersonNames.FullOrEmail(rows[0].FirstName, rows[0].LastName, rows[0].Email);
        var organisations = rows
            .Where(row => row.OrganisationName is not null)
            .GroupBy(row => row.IsOperator == true
                ? $"{row.OrganisationName}, a compliance scheme operator"
                : row.OrganisationName)
            .Select(group => (Name: group.Key, IsPast: group.All(row => row.IsPast)))
            .OrderBy(organisation => organisation.IsPast)
            .Select(organisation => organisation.IsPast ? $"{organisation.Name} (past)" : organisation.Name)
            .ToArray();
        return organisations.Length == 0 ? name : $"{name} ({string.Join("; ", organisations)})";
    }

    private static string DescribeReason(SubsidiaryRow row)
    {
        var reasons = new[] { row.RelationExpiryReason, row.LeaverReason, row.OrganisationChangeReason }
            .Where(reason => !string.IsNullOrWhiteSpace(reason))
            .ToArray();
        return reasons.Length == 0 ? NotRecorded : string.Join(". ", reasons);
    }
}
