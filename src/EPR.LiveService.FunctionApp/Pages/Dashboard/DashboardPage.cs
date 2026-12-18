using System.Globalization;
using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

public sealed class DashboardPage(IPageSql<DashboardPage> sql, DashboardCache cache, TimeProvider clock)
{
    private static readonly TimeSpan CheckForLoadsEvery = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);

    // Lists are searched with a POST, which keeps names out of URLs, where they could be logged.
    [Function("DashboardPage")]
    [AuthorizeFunction(Roles.User, Roles.Admin)]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = "dashboard/{year?}")] HttpRequestData req,
        string? year)
    {
        var windows = await cache.GetAsync("windows", string.Empty, MaxAge, () =>
            sql.QueryAsync<RegistrationWindowRow>("payments", "registration_windows.sql", new { }));
        var deadlines = Deadline.FromWindows(windows.Value);

        var deadline = Choose(deadlines, year, req.Query.Get("deadline"));
        if (deadline is null)
        {
            return await req.MessagePageAsync(
                HttpStatusCode.NotFound,
                "Deadline not found",
                "There are no deadlines recorded for this. The dashboard starts at the 2026 registration year.");
        }

        var load = await cache.GetAsync("latest load", string.Empty, CheckForLoadsEvery, async () =>
            (await sql.QueryAsync<LatestLoadRow>("synapse", "latest_load.sql", new { })).Single());

        var listKey = req.Query.Get("list");
        if (!string.IsNullOrEmpty(listKey))
        {
            return DashboardList.For(deadline).FirstOrDefault(item => item.Key == listKey) is { } list
                ? await ListAsync(req, deadline, list, load.Value)
                : await req.MessagePageAsync(
                    HttpStatusCode.NotFound, "List not found", "The dashboard doesn't have this list for this deadline.");
        }

        var counts = await cache.GetAsync(deadline.Link, load.Value.Version, MaxAge, () => CountAsync(deadline));

        return await req.HtmlPageAsync(TemplateRenderer.RenderPage<DashboardPage>(
            "Dashboard.sbn", DashboardViewModel.Build(deadline, deadlines, load, counts, clock.GetUtcNow())));
    }

    private Deadline? Choose(IReadOnlyList<Deadline> deadlines, string? year, string? key)
    {
        if (!string.IsNullOrEmpty(year))
        {
            deadlines = int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? deadlines.Where(deadline => deadline.Year == number).ToArray()
                : [];
        }

        var current = Deadline.Current(deadlines, clock.GetUtcNow().UtcDateTime);
        return string.IsNullOrEmpty(key)
            ? current
            : deadlines.FirstOrDefault(deadline => deadline.Year == current?.Year && deadline.Key == key);
    }

    /// <summary>
    /// Not cached, because few people open each list.
    /// </summary>
    private async Task<HttpResponseData> ListAsync(
        HttpRequestData req, Deadline deadline, DashboardList list, LatestLoadRow load)
    {
        var schemes = (await cache.GetAsync("schemes", string.Empty, MaxAge, () =>
            sql.QueryAsync<SchemeRow>("synapse", "schemes.sql", new { }))).Value;

        using var reader = new StreamReader(req.Body);
        var form = QueryHelpers.ParseQuery(await reader.ReadToEndAsync());
        var scheme = form.ContainsKey("scheme") ? Field("scheme") : list.DefaultScheme;
        var term = Field("q");
        if (scheme is not (null or SchemeFilter.AnyScheme or SchemeFilter.NoScheme) && schemes.All(item => item.ExternalId != scheme))
        {
            return await req.MessagePageAsync(
                HttpStatusCode.BadRequest, "Scheme not recognised", "Go back and choose a scheme from the list.");
        }

        try
        {
            return await RenderAsync(await ListRowsAsync(deadline, list, scheme, term), null, HttpStatusCode.OK);
        }
        catch (TooManyRowsException ex)
        {
            return await RenderAsync(
                [], $"{ex.Message} Choose a scheme or search for an organisation.", HttpStatusCode.BadRequest);
        }

        string? Field(string name) =>
            form.TryGetValue(name, out var value) && value.ToString().Trim() is { Length: > 0 } text ? text : null;

        Task<HttpResponseData> RenderAsync(IReadOnlyList<ListRow> rows, string? error, HttpStatusCode statusCode) =>
            req.HtmlPageAsync(
                TemplateRenderer.RenderPage<DashboardPage>(
                    "DashboardList.sbn",
                    DashboardListViewModel.Build(deadline, list, load, schemes, scheme, term, rows, error)),
                statusCode);
    }

    private async Task<IReadOnlyList<ListRow>> ListRowsAsync(
        Deadline deadline, DashboardList list, string? scheme, string? term) => list.Kind switch
        {
            ListKind.MissingRegistration => await sql.QueryAsync<MissingRegistrationRow>(
                "synapse", "missing_registration.sql",
                new { deadline.Year, deadline.Size, Scheme = scheme, Term = term }),
            ListKind.MissingPackaging => await sql.QueryAsync<MissingPackagingRow>(
                "synapse", "missing_packaging.sql",
                new { deadline.Year, list.Period!.Size, PackagingPeriod = list.Period.Code, Scheme = scheme, Term = term }),
            _ => await sql.QueryAsync<NeverRegisteredRow>(
                "synapse", "never_registered.sql", new { deadline.Year, Scheme = scheme, Term = term })
        };

    private async Task<DashboardCounts> CountAsync(Deadline deadline)
    {
        var parameters = new { deadline.Year, deadline.Size, DayAfterDeadline = deadline.DayAfter };
        var registration = sql.QueryAsync<RegistrationCountRow>(
            "synapse", "registration.sql", new { deadline.Year, deadline.Size });
        var registrationTiming = sql.QueryAsync<RegistrationTimingRow>("synapse", "registration_timing.sql", parameters);
        var packaging = Task.WhenAll(deadline.PackagingPeriods.Select(period => CountPackagingAsync(deadline, period)));
        var submissions = sql.QueryAsync<SubmissionCountRow>("synapse", "submissions.sql", parameters);
        var resubmissions = sql.QueryAsync<ResubmissionRow>(
            "synapse", "resubmissions.sql", new { deadline.Year, deadline.Size });

        var activity = sql.QueryAsync<ActivityRow>("synapse", "recent_activity.sql", new { });

        await Task.WhenAll(registration, registrationTiming, packaging, submissions, resubmissions, activity);
        return new DashboardCounts(
            await registration,
            (await registrationTiming).Single(),
            await packaging,
            await submissions,
            await resubmissions,
            await activity);
    }

    private async Task<PackagingCounts> CountPackagingAsync(Deadline deadline, PackagingPeriod period)
    {
        var counts = sql.QueryAsync<PackagingCountRow>(
            "synapse", "packaging.sql", new { deadline.Year, period.Size, PackagingPeriod = period.Code });
        var timing = sql.QueryAsync<PackagingTimingRow>(
            "synapse", "packaging_timing.sql",
            new { deadline.Year, PackagingPeriod = period.Code, DayAfterDeadline = deadline.DayAfter });

        await Task.WhenAll(counts, timing);
        return new PackagingCounts(period, await counts, (await timing).Single());
    }
}

public sealed record DashboardCounts(
    IReadOnlyList<RegistrationCountRow> Registration,
    RegistrationTimingRow RegistrationTiming,
    IReadOnlyList<PackagingCounts> Packaging,
    IReadOnlyList<SubmissionCountRow> Submissions,
    IReadOnlyList<ResubmissionRow> Resubmissions,
    IReadOnlyList<ActivityRow> Activity);

public sealed record PackagingCounts(PackagingPeriod Period, IReadOnlyList<PackagingCountRow> Rows, PackagingTimingRow Timing);
