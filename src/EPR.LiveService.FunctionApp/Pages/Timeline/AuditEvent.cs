using System.Globalization;
using System.Text.Json;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

/// <summary>
/// One audit row with its old and new values parsed. The audit log's own Changes column
/// can list columns that didn't change, so this compares the values instead.
/// </summary>
public sealed class AuditEvent(AuditEventRow row)
{
    private const string Hidden = "(hidden)";

    // The timeline only needs to show that an invite token was set or cleared.
    private static readonly HashSet<string> HiddenFields = ["InviteToken"];

    private readonly Dictionary<string, string?> _old = Parse(row.OldValues);
    private readonly Dictionary<string, string?> _new = Parse(row.NewValues);

    public AuditEventRow Row { get; } = row;

    public bool IsAdded => Row.Operation == "Added";
    public bool IsDeleted => Row.Operation == "Deleted";

    public bool Is(string entity) => Row.Entity == entity;

    public string? Old(string field) => _old.GetValueOrDefault(field);
    public string? New(string field) => _new.GetValueOrDefault(field);

    public int? OldInt(string field) => ToInt(Old(field));
    public int? NewInt(string field) => ToInt(New(field));
    public int? LatestInt(string field) => NewInt(field) ?? OldInt(field);

    public bool Changed(string field) => Row.Operation == "Modified" && Old(field) != New(field);

    public bool WasSoftDeleted => Changed("IsDeleted") && IsTrue(New("IsDeleted"));

    /// <summary>
    /// Every field that was set, changed or deleted, for showing as evidence.
    /// </summary>
    public IReadOnlyList<FieldChange> FieldChanges() =>
        _old.Keys.Union(_new.Keys)
            .Where(field => Old(field) != New(field))
            .Select(field => HiddenFields.Contains(field)
                ? new FieldChange(field, Hide(Old(field)), Hide(New(field)))
                : new FieldChange(field, Old(field), New(field)))
            .ToArray();

    private static string? Hide(string? value) => string.IsNullOrEmpty(value) ? value : Hidden;

    private static bool IsTrue(string? value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static int? ToInt(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static Dictionary<string, string?> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.EnumerateObject().ToDictionary(
                property => property.Name,
                property => property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.ToString());
        }
        catch (JsonException)
        {
            // Keep the row, but not its text: it could contain a hidden field.
            return new Dictionary<string, string?> { ["Values"] = "(could not be read)" };
        }
    }
}

public sealed record FieldChange(string Field, string? Old, string? New);
