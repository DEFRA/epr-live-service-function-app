using EPR.LiveService.FunctionApp.Pages;

namespace EPR.LiveService.FunctionApp.UnitTests.TestSupport.Fakes;

/// <summary>
/// Returns canned rows for a page's SQL files, and checks that each file really is
/// embedded in the page's folder.
/// </summary>
internal sealed class FakePageSql<TPage> : IPageSql<TPage>
{
    private readonly Dictionary<string, object> _rows = [];

    public Dictionary<string, object> Parameters { get; } = [];

    public FakePageSql<TPage> Returns<T>(string fileName, params T[] rows)
    {
        _rows[fileName] = rows;
        return this;
    }

    public FakePageSql<TPage> HasTooManyRows(string fileName)
    {
        _rows[fileName] = new TooManyRowsException(1000);
        return this;
    }

    public Task<IReadOnlyList<T>> QueryAsync<T>(string target, string fileName, object parameters)
    {
        var resourceName = $"{typeof(TPage).Namespace}.Sql.{target}.{fileName}";
        if (typeof(TPage).Assembly.GetManifestResourceInfo(resourceName) is null)
        {
            throw new FileNotFoundException(resourceName);
        }

        Parameters[fileName] = parameters;
        return _rows[fileName] is Exception exception
            ? Task.FromException<IReadOnlyList<T>>(exception)
            : Task.FromResult<IReadOnlyList<T>>((T[])_rows[fileName]);
    }
}
