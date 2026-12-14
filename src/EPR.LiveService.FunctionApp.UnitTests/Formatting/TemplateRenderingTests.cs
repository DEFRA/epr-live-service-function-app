using System.Dynamic;
using EPR.LiveService.FunctionApp.Formatting;
using EPR.LiveService.FunctionApp.Queries;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPR.LiveService.FunctionApp.UnitTests.Formatting;

[TestClass]
public class TemplateRenderingTests
{
    [TestMethod]
    public void QueryFormPage_ShouldPinCdnScriptWithIntegrityAndAnonymousCors()
    {
        var html = QueryFormPage.Build(new QueryDefinition
        {
            Id = "user_lookup",
            DisplayName = "User lookup",
            Description = "Find a user"
        });

        // Keep the URL and hash paired when upgrading List.js.
        html.Should().MatchRegex(
            "<script\\s+src=\"https://cdnjs\\.cloudflare\\.com/ajax/libs/list\\.js/2\\.3\\.1/list\\.min\\.js\"" +
            "\\s+integrity=\"sha512-93wYgwrIFL\\+b\\+P3RvYxi/WUFRXXUDSLCT2JQk9zhVGXuS2mHl2axj6d\\+R6pP\\+gcU5isMHRj1u0oYE/mWyt/RjA==\"" +
            "\\s+crossorigin=\"anonymous\"></script>");
    }

    [TestMethod]
    public void QueryFormPage_ShouldRenderSharedStylesPartial()
    {
        var definition = new QueryDefinition
        {
            Id = "organisation_details",
            DisplayName = "Organisation details",
            Description = "Find an organisation",
            Parameters =
            [
                new QueryParameterDefinition
                {
                    Name = "OrganisationId",
                    Label = "Organisation ID",
                    Type = "number"
                }
            ]
        };

        var html = QueryFormPage.Build(definition);

        html.Should().Contain("<style>");
        html.Should().Contain("font-family: system-ui, sans-serif;");
        html.Should().Contain("Organisation details");
        html.Should().Contain("""const queryId = "organisation_details";""");
        html.Should().Contain("type=\"number\"");
    }

    [TestMethod]
    public void QueryFormPage_ShouldRenderBackToQueriesLink()
    {
        var definition = new QueryDefinition
        {
            Id = "organisation_details",
            DisplayName = "Organisation details",
            Description = "Find an organisation",
            Parameters = []
        };

        var html = QueryFormPage.Build(definition);

        html.Should().Contain("href=\"/api/queries\"");
    }

    [TestMethod]
    public void ListQueries_ShouldRenderResendEprPackagingFeature()
    {
        var html = TemplateRenderer.Render(
            "ListQueries.sbn",
            new { Definitions = Array.Empty<QueryDefinition>() });

        html.Should().Contain("href=\"/api/resend-invite-email\"");
        html.Should().Contain("Re-send Invitation Email");
        html.Should().Contain("Send the invitation email again using GOV.UK Notify.");
    }

    [TestMethod]
    public void ListQueries_ShouldSeparateStaticAndDefinitionQueriesIntoAccessibleTabs()
    {
        var definition = new QueryDefinition
        {
            Id = "organisation_details",
            DisplayName = "Organisation details",
            Description = "Find an organisation",
            Parameters = []
        };

        var html = TemplateRenderer.Render(
            "ListQueries.sbn",
            new { Definitions = new[] { definition } });

        html.Should().Contain("role=\"tablist\"");
        html.Should().Contain("id=\"update-queries-tab\"");
        html.Should().Contain("id=\"definition-queries-tab\"");
        html.Should().Contain("id=\"update-queries-panel\" role=\"tabpanel\"");
        html.Should().Contain("id=\"definition-queries-panel\" role=\"tabpanel\"");
        html.Should().Contain("href=\"/api/resend-invite-email\"");
        html.Should().Contain("href=\"/api/query/organisation_details\"");
        html.Should().Contain("ArrowRight");
        html.Should().Contain("ArrowLeft");
    }

    [TestMethod]
    public void QueryFormPage_WithMultipleOutputs_ShouldRenderRadioButtonsInDeclaredOrder()
    {
        var definition = new QueryDefinition
        {
            Id = "organisation_details",
            DisplayName = "Organisation details",
            Description = "Find an organisation",
            Parameters = [],
            Outputs = [QueryOutputFormat.Csv, QueryOutputFormat.Html]
        };

        var html = QueryFormPage.Build(definition);

        html.Should().Contain("<legend>Output format</legend>");
        html.Should().Contain("value=\"csv\" checked");
        html.Should().Contain("value=\"html\"");
        html.Should().NotContain("type=\"hidden\" name=\"output\"");
    }

    [TestMethod]
    public void QueryFormPage_WithSingleOutput_ShouldRenderHiddenFieldInsteadOfRadios()
    {
        var definition = new QueryDefinition
        {
            Id = "registration_submission_events",
            DisplayName = "Registration submission events",
            Description = "A big report",
            Parameters = [],
            Outputs = [QueryOutputFormat.Csv]
        };

        var html = QueryFormPage.Build(definition);

        html.Should().Contain("<input type=\"hidden\" name=\"output\" value=\"csv\" />");
        html.Should().NotContain("<legend>Output format</legend>");
        html.Should().NotContain("type=\"radio\" name=\"output\"");
    }

    [TestMethod]
    public void EveryQueryOutputFormat_ShouldHaveDisplayMetadata()
    {
        // With the attribute-based metadata, there's no compiler warning if a
        // new QueryOutputFormat value is missing its [QueryOutputFormatMetadata]
        // attribute — this test is the actual safety net: it fails in CI rather
        // than the first time someone opens that format's form.
        foreach (var format in Enum.GetValues<QueryOutputFormat>())
        {
            format.DisplayName().Should().NotBeNullOrWhiteSpace();
            format.Hint().Should().NotBeNullOrWhiteSpace();
            format.Key().Should().NotBeNullOrWhiteSpace();
        }
    }

    [TestMethod]
    public void HtmlTableFormatter_ShouldRenderEscapedTableFragment()
    {
        dynamic row = new ExpandoObject();
        row.Name = "<script>alert(1)</script>";

        var html = HtmlTableFormatter.ToHtmlTable(new[] { row });

        html.Should().Contain("id=\"query-results-list\"");
        html.Should().Contain("&lt;script&gt;alert(1)&lt;/script&gt;");
        html.Should().NotContain("<script>alert(1)</script>");
    }

    [TestMethod]
    public void AsciiTableFormatter_ShouldRenderEscapedPreFragment()
    {
        var html = AsciiTableFormatter.WrapAsFragment("<unsafe>");

        html.Should().Be("<pre>&lt;unsafe&gt;</pre>");
    }

    [TestMethod]
    public void Render_WithUnknownTemplateName_ShouldThrowFileNotFoundException()
    {
        var act = () => TemplateRenderer.Render("DoesNotExist.sbn", new { });
    
        act.Should().Throw<FileNotFoundException>().WithMessage("*DoesNotExist.sbn*");
    }
    
    [TestMethod]
    public void QueryFormPage_WithSelectParameter_ShouldRenderRadioOptionsWithFirstChecked()
    {
        var definition = new QueryDefinition
        {
            Id = "organisation_details",
            DisplayName = "Organisation details",
            Description = "Find an organisation",
            Parameters =
            [
                new QueryParameterDefinition
                {
                    Name = "Nation",
                    Label = "Nation",
                    Type = "select",
                    Options =
                    [
                        new SelectOption { Value = "england", Label = "England" },
                        new SelectOption { Value = "wales", Label = "Wales" }
                    ]
                }
            ]
        };
    
        var html = QueryFormPage.Build(definition);
    
        html.Should().Contain("<legend>Nation</legend>");
        html.Should().Contain("value=\"england\" checked");
        html.Should().Contain("value=\"wales\"");
        html.Should().Contain("England");
        html.Should().Contain("Wales");
    }
    
    [TestMethod]
    public void QueryFormPage_WithMultiselectParameter_ShouldRenderEveryOptionAsACheckedCheckbox()
    {
        var html = QueryFormPage.Build(new QueryRegistry().Get("submission_events"));

        html.Should().Contain("<legend>Event types</legend>");
        html.Should().Contain("type=\"checkbox\" name=\"EventTypes\" value=\"Submitted\" checked");
        html.Should().Contain("type=\"checkbox\" name=\"EventTypes\" value=\"RegulatorPoMDecision\" checked");
        html.Should().Contain("<fieldset data-multiselect data-required data-depends-on=\"SubmissionType\">");
    }

    [TestMethod]
    public void QueryFormPage_WithDateParameter_ShouldRenderDateInput()
    {
        var definition = new QueryDefinition
        {
            Id = "organisation_details",
            DisplayName = "Organisation details",
            Description = "Find an organisation",
            Parameters = [new QueryParameterDefinition { Name = "SubmittedFrom", Label = "Submitted from", Type = "date" }]
        };
    
        var html = QueryFormPage.Build(definition);
    
        html.Should().Contain("type=\"date\"");
    }
}
