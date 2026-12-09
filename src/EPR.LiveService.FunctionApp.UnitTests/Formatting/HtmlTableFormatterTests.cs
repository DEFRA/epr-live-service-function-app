using System.Dynamic;
using EPR.LiveService.FunctionApp.Formatting;
using EPR.LiveService.FunctionApp.UnitTests.TestSupport.Http;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Formatting;

[TestClass]
public class HtmlTableFormatterTests
{
    [TestMethod]
    public async Task WriteAsync_ShouldWriteRenderedHtmlTable()
    {
        dynamic row = new ExpandoObject();
        row.Name = "Joe";
        var response = TestHttpResponseData.Create(new TestFunctionContext());

        await new HtmlTableFormatter().WriteAsync(response, "user_lookup", new[] { row });

        response.ReadBodyAsString().Should().Contain("Joe");
    }

    [TestMethod]
    public void ToHtmlTable_WithMoreThanScribanDefaultLoopLimit_ShouldRenderAllRows()
    {
        const int rowCount = 1500;
        var rows = Enumerable.Range(1, rowCount).Select(i =>
        {
            dynamic row = new ExpandoObject();
            row.Id = i;
            return (object)row;
        });

        var html = HtmlTableFormatter.ToHtmlTable(rows);

        html.Should().Contain($">{rowCount}</td>");
        html.Split("<tr>").Length.Should().Be(rowCount + 2);
    }
}
