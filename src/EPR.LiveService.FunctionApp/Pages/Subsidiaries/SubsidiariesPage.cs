using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.Subsidiaries;

public sealed class SubsidiariesPage(IPageSql<SubsidiariesPage> sql)
{
    [Function("SubsidiariesPage")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "organisations/{reference}/subsidiaries")] HttpRequestData req,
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

        IReadOnlyList<SubsidiaryRow> subsidiaries;
        IReadOnlyList<UserRow> users;
        try
        {
            subsidiaries = await sql.QueryAsync<SubsidiaryRow>(
                "accounts", "subsidiaries.sql", new { OrganisationId = organisation.Id, Term = term });
            users = await sql.QueryAsync<UserRow>("accounts", "users.sql", new
            {
                // Everyone who hasn't accepted an invitation shares the empty sign-in ID.
                SignInIds = subsidiaries
                    .Select(row => row.AddedBySignInId)
                    .OfType<Guid>()
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .ToArray(),
                UserIds = subsidiaries
                    .Where(row => row.RelationToDate is not null)
                    .Select(row => row.LastChangedByUserId)
                    .Distinct()
                    .ToArray()
            });
        }
        catch (TooManyRowsException ex)
        {
            return await RenderAsync(
                req,
                SubsidiariesViewModel.Build(organisation, term, [], [], $"{ex.Message} Search for a subsidiary instead."),
                HttpStatusCode.BadRequest);
        }

        return await RenderAsync(
            req, SubsidiariesViewModel.Build(organisation, term, subsidiaries, users, null), HttpStatusCode.OK);
    }

    private static Task<HttpResponseData> RenderAsync(
        HttpRequestData req, SubsidiariesViewModel model, HttpStatusCode statusCode) =>
        req.HtmlPageAsync(
            TemplateRenderer.RenderPage<SubsidiariesPage>("Subsidiaries.sbn", model), statusCode);
}
