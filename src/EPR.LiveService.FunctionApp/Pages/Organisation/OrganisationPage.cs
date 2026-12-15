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
        IReadOnlyList<ParentRow> parents;
        IReadOnlyList<SubsidiaryCountsRow> subsidiaryCounts;
        IReadOnlyList<SchemeMembershipRow> memberships;
        IReadOnlyList<SchemeRow> schemes;
        try
        {
            people = await sql.QueryAsync<PersonRow>(
                "accounts", "people.sql", new { OrganisationId = organisation.Id });
            parents = await sql.QueryAsync<ParentRow>(
                "accounts", "parents.sql", new { OrganisationId = organisation.Id });
            subsidiaryCounts = await sql.QueryAsync<SubsidiaryCountsRow>(
                "accounts", "subsidiary_counts.sql", new { OrganisationId = organisation.Id });
            memberships = await sql.QueryAsync<SchemeMembershipRow>(
                "accounts", "scheme_memberships.sql", new { OrganisationId = organisation.Id });
            schemes = await sql.QueryAsync<SchemeRow>(
                "accounts", "schemes.sql", new { OrganisationId = organisation.Id });
        }
        catch (TooManyRowsException ex)
        {
            return await req.MessagePageAsync(
                HttpStatusCode.BadRequest, "Too much to show", ex.Message);
        }

        Guid? person = Guid.TryParse(req.Query.Get("person"), out var id) ? id : null;
        var model = OrganisationViewModel.Build(
            organisation,
            people,
            new OrganisationRelationships(parents, subsidiaryCounts[0], memberships, schemes),
            person);
        return await req.HtmlPageAsync(
            TemplateRenderer.RenderPage<OrganisationPage>("Organisation.sbn", model));
    }
}
