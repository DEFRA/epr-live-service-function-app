using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.Organisation;

public sealed class OrganisationPage(IPageSql<OrganisationPage> sql)
{
    [Function("OrganisationPage")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "organisations/{reference}")] HttpRequestData req,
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
        IReadOnlyList<PersonRow> people;
        try
        {
            people = await sql.QueryAsync<PersonRow>(
                "accounts", "people.sql", new { OrganisationId = organisation.Id });
        }
        catch (TooManyRowsException ex)
        {
            return await req.MessagePageAsync(
                HttpStatusCode.BadRequest, "Too many people to show", ex.Message);
        }

        Guid? person = Guid.TryParse(req.Query.Get("person"), out var id) ? id : null;
        var model = OrganisationViewModel.Build(organisation, people, person);
        return await req.HtmlPageAsync(
            TemplateRenderer.RenderPage<OrganisationPage>("Organisation.sbn", model));
    }
}
