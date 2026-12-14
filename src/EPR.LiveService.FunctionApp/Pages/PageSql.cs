using System.Diagnostics.CodeAnalysis;
using Dapper;
using EPR.LiveService.FunctionApp.Queries;
using EPR.LiveService.FunctionApp.Sql;

namespace EPR.LiveService.FunctionApp.Pages;

[ExcludeFromCodeCoverage(Justification = "Needs a real SQL connection.")]
public sealed class PageSql<TPage>(
    ISqlConnectionFactory connectionFactory,
    QueryResultLimit resultLimit) : IPageSql<TPage>
{
    public async Task<IReadOnlyList<T>> QueryAsync<T>(string target, string fileName, object parameters)
    {
        var sql = await LoadAsync(target, fileName);

        await using var connection = await connectionFactory.CreateConnectionAsync(target);
        await using var reader = await connection.ExecuteReaderAsync(resultLimit.Apply(sql), parameters);

        var rows = resultLimit.Read<T>(reader);
        return rows.Count > resultLimit.MaxRows
            ? throw new TooManyRowsException(resultLimit.MaxRows)
            : rows;
    }

    private static async Task<string> LoadAsync(string target, string fileName)
    {
        var resourceName = $"{typeof(TPage).Namespace}.Sql.{target}.{fileName}";

        await using var stream = typeof(TPage).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"SQL resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }
}
