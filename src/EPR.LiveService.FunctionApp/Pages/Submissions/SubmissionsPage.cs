using System.Globalization;
using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.Submissions;

public sealed class SubmissionsPage(IPageSql<SubmissionsPage> sql)
{
    [Function("SubmissionsPage")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "organisations/{reference}/submissions")] HttpRequestData req,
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

        var requestedDate = req.Query.Get("on");
        DateOnly? on = null;
        if (!string.IsNullOrEmpty(requestedDate))
        {
            if (!DateOnly.TryParseExact(
                    requestedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                || date == DateOnly.MaxValue)
            {
                return await req.MessagePageAsync(
                    HttpStatusCode.BadRequest, "Date not recognised", "The date must look like 2026-03-31.");
            }

            on = date;
        }

        try
        {
            var organisation = organisations[0];
            var files = await sql.QueryAsync<FileRow>(
                "synapse", "files.sql", new { Reference = organisation.ReferenceNumber });
            var submissionIds = files
                .Select(file => file.SubmissionId)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var events = submissionIds.Length == 0
                ? []
                : await sql.QueryAsync<EventRow>("synapse", "events.sql", new { SubmissionIds = submissionIds });

            return await req.HtmlPageAsync(TemplateRenderer.RenderPage<SubmissionsPage>(
                "Submissions.sbn", SubmissionsViewModel.Build(organisation, files, events, on)));
        }
        catch (TooManyRowsException ex)
        {
            return await req.MessagePageAsync(HttpStatusCode.BadRequest, "Too much to show", ex.Message);
        }
    }
}
