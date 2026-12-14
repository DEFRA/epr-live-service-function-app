using System.Collections.Specialized;
using System.Globalization;
using Dapper;

namespace EPR.LiveService.FunctionApp.Queries;

public static class QueryParameterBinder
{
    public static DynamicParameters Build(QueryDefinition definition, NameValueCollection query)
    {
        var parameters = new DynamicParameters();

        foreach (var paramDef in definition.Parameters)
        {
            if (paramDef.Type == "multiselect")
            {
                parameters.Add(paramDef.Name, GetSelectedValues(paramDef, query));
                continue;
            }

            var raw = query.Get(paramDef.Name);

            if (string.IsNullOrEmpty(raw))
            {
                if (paramDef.Required)
                {
                    throw new ArgumentException($"Missing required parameter '{paramDef.Name}'");
                }

                parameters.Add(paramDef.Name, null);
                continue;
            }

            object typedValue;
            try
            {
                typedValue = paramDef.Type switch
                {
                    "number" => decimal.Parse(raw, CultureInfo.InvariantCulture),
                    "date" => DateTime.Parse(raw, CultureInfo.InvariantCulture),
                    _ => raw
                };
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                throw new ArgumentException(
                    $"Parameter '{paramDef.Name}' has an invalid {paramDef.Type} value: '{raw}'", ex);
            }

            parameters.Add(paramDef.Name, typedValue);
        }

        return parameters;
    }

    // Each ticked checkbox arrives as its own name=value pair. Bound as an array,
    // which Dapper expands when the script uses "IN @Name" (no parentheses).
    private static string[] GetSelectedValues(QueryParameterDefinition paramDef, NameValueCollection query)
    {
        var values = (query.GetValues(paramDef.Name) ?? [])
            .Where(value => !string.IsNullOrEmpty(value))
            .ToArray();

        if (values.Length == 0 && paramDef.Required)
        {
            throw new ArgumentException($"Select at least one option for '{paramDef.Name}'");
        }

        return values;
    }
}
