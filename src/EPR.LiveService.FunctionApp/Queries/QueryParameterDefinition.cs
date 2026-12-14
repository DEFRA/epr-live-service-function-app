namespace EPR.LiveService.FunctionApp.Queries;

/// <summary>
/// A single choice offered by a "select" or "multiselect" parameter, rendered as
/// one radio button or checkbox in the generated form.
/// </summary>
public class SelectOption
{
    public string Value { get; set; } = default!;

    public string Label { get; set; } = default!;

    /// <summary>
    /// For a "multiselect" with OptionsDependOn set: the values of that other
    /// parameter for which this option is offered. Omit to always offer it.
    /// </summary>
    public List<string>? ShowFor { get; set; }
}

/// <summary>
/// Describes a single parameter expected by a query, used both to validate/convert
/// incoming query-string values and to let the frontend render an appropriate input.
/// </summary>
public class QueryParameterDefinition
{
    public string Name { get; set; } = default!;

    public string Label { get; set; } = default!;

    /// <summary>
    /// One of "text" | "number" | "date" | "select" | "multiselect". Drives both server-side type
    /// conversion and the frontend's choice of input element. "select" renders as
    /// a radio-button group instead of a free-text/number/date input; "multiselect"
    /// renders as checkboxes (all ticked by default) and binds as a string array,
    /// for use in the script as "IN @Name".
    /// </summary>
    public string Type { get; set; } = "text";

    public bool Required { get; set; } = true;

    /// <summary>
    /// Only populated when Type is "select" or "multiselect" — the set of choices
    /// to render as radio buttons or checkboxes. Each option's Value is submitted as the parameter's raw
    /// string value, same as any other text parameter.
    /// </summary>
    public List<SelectOption>? Options { get; set; }

    /// <summary>
    /// Name of a "select" parameter in the same query whose current choice decides
    /// which of this "multiselect" parameter's options are offered, via ShowFor.
    /// </summary>
    public string? OptionsDependOn { get; set; }
}