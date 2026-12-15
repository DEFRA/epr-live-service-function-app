using System.Text.RegularExpressions;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

/// <summary>
/// Reads the log of manual account deletions. It records who ran the script, but not why.
/// </summary>
public static partial class ManualDeletions
{
    private const string OldScript = "SP_REMOVE_ORGANISATION_DATA_SOFT";
    private const string Update = "ACCOUNT_DELETION_UPDATE";
    private const string Rollback = "ACCOUNT_DELETION_ROLLBACK";

    public static IReadOnlyList<TimelineEntry> Build(IEnumerable<ManualDeletionRow> rows) =>
        rows.Where(row => row.LogIsAvailable).Select(Describe).OfType<TimelineEntry>().ToArray();

    private static TimelineEntry? Describe(ManualDeletionRow row)
    {
        var arguments = row.Arguments ?? string.Empty;
        var rowsUpdated = RowsUpdated().Match(arguments);

        // These runs finished without changing anything.
        if (rowsUpdated.Success && rowsUpdated.Groups[1].Value == "0")
        {
            return null;
        }

        var change = ChangeNumber().Match(arguments);
        var (kind, title) = row.SpName?.TrimStart('#') switch
        {
            OldScript or Update =>
                (TimelineEntryKind.ManualDeletion, "The organisation and everyone in it were deleted manually"),
            Rollback =>
                (TimelineEntryKind.ManualDeletionRolledBack, "The manual account deletion was rolled back"),
            _ => (TimelineEntryKind.Other, $"Other change: {row.SpName} was run")
        };

        return new TimelineEntry
        {
            Timestamp = row.RunDate ?? DateTimeOffset.MinValue,
            Kind = kind,
            Title = title,
            Actor = string.IsNullOrWhiteSpace(row.SystemUser) ? "Not recorded" : row.SystemUser,
            Details = change.Success ? [$"Change number: {change.Groups[1].Value}"] : []
        };
    }

    // The old script writes "Rows updated = 12" and the newer one writes "RowsUpdated=12".
    [GeneratedRegex(@"Rows ?updated ?= ?(\d+)", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RowsUpdated();

    [GeneratedRegex("^Change=([^;]+);", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ChangeNumber();
}
