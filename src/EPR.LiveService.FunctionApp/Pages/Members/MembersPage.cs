using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.Members;

public sealed class MembersPage(IPageSql<MembersPage> sql)
{
    [Function("MembersPage")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "organisations/{reference}/members")] HttpRequestData req,
        string reference)
    {
        var organisations = await sql.QueryAsync<OrganisationRow>(
            "accounts", "organisation.sql", new { Reference = reference });
        if (organisations.Count == 0)
        {
            return await req.MessagePageAsync(
                HttpStatusCode.NotFound,
                "Organisation not found",
                $"No organisation has the reference number {reference}.");
        }

        var organisation = organisations[0];
        var term = req.Query.Get("q")?.Trim();
        term = string.IsNullOrEmpty(term) ? null : term;

        var requestedScheme = req.Query.Get("scheme");
        Guid? scheme = null;
        if (!string.IsNullOrEmpty(requestedScheme))
        {
            if (!Guid.TryParse(requestedScheme, out var id))
            {
                return await req.MessagePageAsync(
                    HttpStatusCode.BadRequest, "Scheme not recognised", "The scheme must be an external ID (UUID).");
            }

            scheme = id;
        }

        try
        {
            var members = await sql.QueryAsync<MemberRow>("accounts", "members.sql", new
            {
                OrganisationId = organisation.Id,
                SchemeExternalId = scheme,
                Term = term
            });
            return await RenderAsync(
                req, MembersViewModel.Build(organisation, scheme, term, members, null), HttpStatusCode.OK);
        }
        catch (TooManyRowsException ex)
        {
            return await RenderAsync(
                req,
                MembersViewModel.Build(organisation, scheme, term, [], $"{ex.Message} Search for a member instead."),
                HttpStatusCode.BadRequest);
        }
    }

    private static Task<HttpResponseData> RenderAsync(
        HttpRequestData req, MembersViewModel model, HttpStatusCode statusCode) =>
        req.HtmlPageAsync(TemplateRenderer.RenderPage<MembersPage>("Members.sbn", model), statusCode);
}
