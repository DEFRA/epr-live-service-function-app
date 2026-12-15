using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.FindOrganisation;

public sealed class FindOrganisationPage(IPageSql<FindOrganisationPage> sql, SearchLimit limit)
{
    [Function("FindOrganisation")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "find-organisation")] HttpRequestData req)
    {
        var term = req.Query.Get("q")?.Trim();
        if (string.IsNullOrEmpty(term))
        {
            return await RenderAsync(req, string.Empty, [], HttpStatusCode.BadRequest);
        }

        var matches = await sql.QueryAsync<OrganisationMatch>(
            "accounts", "organisations.sql", new { Term = term, limit.MaxResults });

        return matches is [{ Link: { } link }]
            ? req.SeeOther(link)
            : await RenderAsync(req, term, matches, HttpStatusCode.OK);
    }

    private Task<HttpResponseData> RenderAsync(
        HttpRequestData req,
        string term,
        IReadOnlyList<OrganisationMatch> matches,
        HttpStatusCode statusCode)
    {
        var tooMany = matches.Count > limit.MaxResults;
        var html = TemplateRenderer.RenderPage<FindOrganisationPage>("FindOrganisation.sbn", new
        {
            Term = term,
            TooMany = tooMany,
            limit.MaxResults,
            Matches = tooMany ? [] : matches
        });
        return req.HtmlPageAsync(html, statusCode);
    }
}
