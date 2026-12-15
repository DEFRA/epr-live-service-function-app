using System.Diagnostics.CodeAnalysis;

namespace EPR.LiveService.FunctionApp.Pages;

/// <summary>
/// Runs the SQL files in a page's own folder.
/// </summary>
[SuppressMessage("Major Code Smell", "S2326:Unused type parameters should be removed",
    Justification = "TPage picks which page folder the SQL is loaded from.")]
public interface IPageSql<TPage>
{
    /// <summary>
    /// Runs Sql/{target}/{fileName} from the page's folder and maps each row to T.
    /// Throws <see cref="TooManyRowsException"/> rather than returning partial results.
    /// </summary>
    Task<IReadOnlyList<T>> QueryAsync<T>(string target, string fileName, object parameters);
}

public sealed class TooManyRowsException(int maxRows)
    : Exception($"The results exceed the limit of {maxRows} rows.");
