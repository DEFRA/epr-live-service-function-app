using System.Globalization;

namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed record ListOrganisation(string ReferenceNumber, string Name, string Link, string CurrentScheme, string? RegistrationSentBy);

public sealed record ListGroup(string Title, IReadOnlyList<ListOrganisation> Organisations);

public sealed record SchemeChoice(string Value, string Name, bool IsSelected);

public sealed record DashboardListViewModel(
    string Title,
    string Intro,
    string Link,
    string DashboardLink,
    string LoadedText,
    string? SentByHeading,
    IReadOnlyList<SchemeChoice> Schemes,
    string? Term,
    bool IsSearch,
    string SchemeText,
    string TotalText,
    IReadOnlyList<ListGroup> Groups,
    string? Error)
{
    public static DashboardListViewModel Build(
        Deadline deadline,
        DashboardList list,
        LatestLoadRow load,
        IReadOnlyList<SchemeRow> schemes,
        string? scheme,
        string? term,
        IReadOnlyList<ListRow> rows,
        string? error) => new(
            list.Title,
            list.Intro,
            list.Link,
            deadline.Link,
            load.EventLoadFinishedOn is { } loaded ? PageDates.FormatWithTime(loaded) : "Not recorded",
            list.SentByHeading,
            [
                new SchemeChoice(string.Empty, "Everyone", scheme is null),
                new SchemeChoice(SchemeFilter.AnyScheme, "In any scheme", scheme == SchemeFilter.AnyScheme),
                new SchemeChoice(SchemeFilter.NoScheme, "Not in a scheme", scheme == SchemeFilter.NoScheme),
                .. schemes.Select(item => new SchemeChoice(item.ExternalId, item.Name, item.ExternalId == scheme))
            ],
            term,
            scheme != list.DefaultScheme || term is not null,
            SchemeTextFor(scheme, schemes),
            rows.Count == 1 ? "1 organisation" : $"{rows.Count.ToString("N0", CultureInfo.InvariantCulture)} organisations",
            list.GroupsIn(rows.Select(row => row.GroupName))
                .Select(group => new ListGroup(
                    group.Label, rows.Where(row => row.GroupName == group.Name).Select(ToOrganisation).ToArray()))
                .ToArray(),
            error);

    private static string SchemeTextFor(string? scheme, IReadOnlyList<SchemeRow> schemes) => scheme switch
    {
        null => string.Empty,
        SchemeFilter.AnyScheme => " in a scheme",
        SchemeFilter.NoScheme => " not in a scheme",
        _ => $" in {schemes.First(item => item.ExternalId == scheme).Name}"
    };

    private static ListOrganisation ToOrganisation(ListRow row) => new(
        row.ReferenceNumber,
        row.Name ?? "Organisation not found",
        PageLinks.Organisation(row.ReferenceNumber),
        row.CurrentScheme ?? "None",
        (row as RegisteredRow)?.RegistrationSentBy);
}
