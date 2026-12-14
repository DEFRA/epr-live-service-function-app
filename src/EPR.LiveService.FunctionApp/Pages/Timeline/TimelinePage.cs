using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.Timeline;

public sealed class TimelinePage(IPageSql<TimelinePage> sql)
{
    [Function("TimelinePage")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "organisations/{reference}/timeline")] HttpRequestData req,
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
        try
        {
            var people = await sql.QueryAsync<PersonRow>(
                "accounts", "people.sql", new { OrganisationId = organisation.Id });

            PersonRow? person = null;
            var requestedPerson = req.Query.Get("person");
            if (!string.IsNullOrEmpty(requestedPerson))
            {
                person = people.FirstOrDefault(row =>
                    string.Equals(row.PersonExternalId.ToString(), requestedPerson, StringComparison.OrdinalIgnoreCase));
                if (person is null)
                {
                    return await req.MessagePageAsync(
                        HttpStatusCode.NotFound,
                        "Person not found",
                        $"That person isn't connected to the organisation with reference number {reference}.");
                }
            }

            var audit = await sql.QueryAsync<AuditEventRow>("accounts", "audit_events.sql", new
            {
                OrganisationId = organisation.Id,
                OrganisationExternalId = organisation.ExternalId,
                person?.PersonId
            });
            var deletions = await sql.QueryAsync<ManualDeletionRow>(
                "accounts", "manual_deletions.sql", new { Reference = organisation.ReferenceNumber });

            var model = TimelineViewModel.Build(
                organisation, people, audit, deletions, person?.PersonExternalId);
            return await req.HtmlPageAsync(
                TemplateRenderer.RenderPage<TimelinePage>("Timeline.sbn", model));
        }
        catch (TooManyRowsException ex)
        {
            return await req.MessagePageAsync(
                HttpStatusCode.BadRequest,
                "Too many events to show",
                $"{ex.Message} Open the timeline for one person from the organisation page instead.");
        }
    }
}
