using EPR.LiveService.FunctionApp.Pages;
using EPR.LiveService.FunctionApp.Queries;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Pages;

[TestClass]
public class SearchLimitTests
{
    [TestMethod]
    public void MissingSetting_DefaultsTo50() =>
        Create([]).MaxResults.Should().Be(50);

    [TestMethod]
    [DataRow("1", 1)]
    [DataRow("500", 500)]
    [DataRow("999", 999)]
    public void ConfiguredLimit_IsUsed(string value, int expected) =>
        Create(new() { ["Search:MaxResults"] = value }).MaxResults.Should().Be(expected);

    [TestMethod]
    [DataRow("0", "1000")]
    [DataRow("-1", "1000")]
    [DataRow("1000", "1000")]
    [DataRow("250", "250")]
    public void LimitsThatDoNotFitWithinMaxRows_AreRejected(string maxResults, string maxRows)
    {
        Action create = () => Create(new()
        {
            ["Search:MaxResults"] = maxResults,
            ["QueryResults:MaxRows"] = maxRows
        });

        create.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static SearchLimit Create(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new SearchLimit(configuration, new QueryResultLimit(configuration));
    }
}
