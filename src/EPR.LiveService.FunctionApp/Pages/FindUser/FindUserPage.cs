using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.FindUser;

public sealed class FindUserPage(IPageSql<FindUserPage> sql)
{
    public const int MaxResults = 50;

    // A POST keeps email addresses and names out of URLs, where they could be logged.
    [Function("FindUser")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "find-user")] HttpRequestData req)
    {
        using var reader = new StreamReader(req.Body);
        var form = QueryHelpers.ParseQuery(await reader.ReadToEndAsync());
        var term = form.TryGetValue("q", out var value) ? value.ToString().Trim() : string.Empty;

        if (term.Length == 0)
        {
            return await RenderAsync(req, term, [], HttpStatusCode.BadRequest);
        }

        var matches = await sql.QueryAsync<PersonMatch>(
            "accounts", "people.sql", new { Term = term, MaxResults });

        return matches is [{ Link: { } link }]
            ? req.SeeOther(link)
            : await RenderAsync(req, term, matches, HttpStatusCode.OK);
    }

    private static Task<HttpResponseData> RenderAsync(
        HttpRequestData req,
        string term,
        IReadOnlyList<PersonMatch> matches,
        HttpStatusCode statusCode)
    {
        var tooMany = matches.Count > MaxResults;
        var html = TemplateRenderer.RenderPage<FindUserPage>("FindUser.sbn", new
        {
            Term = term,
            TooMany = tooMany,
            MaxResults,
            Matches = tooMany ? [] : matches
        });
        return req.HtmlPageAsync(html, statusCode);
    }
}
