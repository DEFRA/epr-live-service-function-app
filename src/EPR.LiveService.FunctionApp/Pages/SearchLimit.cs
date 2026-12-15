using EPR.LiveService.FunctionApp.Queries;
using Microsoft.Extensions.Configuration;

namespace EPR.LiveService.FunctionApp.Pages;

/// <summary>
/// How many matches the user and organisation searches list before asking for a narrower search.
/// </summary>
public sealed class SearchLimit
{
    public int MaxResults { get; }

    public SearchLimit(IConfiguration configuration, QueryResultLimit resultLimit)
    {
        MaxResults = configuration.GetValue<int>("Search:MaxResults", 50);

        // The searches fetch one extra row, which must fit within the limit on all queries.
        if (MaxResults < 1 || MaxResults >= resultLimit.MaxRows)
        {
            throw new ArgumentOutOfRangeException(nameof(configuration),
                $"Search:MaxResults must be at least 1 and less than QueryResults:MaxRows ({resultLimit.MaxRows}).");
        }
    }
}
