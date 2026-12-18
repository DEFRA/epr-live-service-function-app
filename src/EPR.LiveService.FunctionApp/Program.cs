using Azure.Monitor.OpenTelemetry.Exporter;
using EPR.LiveService.FunctionApp.Configs;
using EPR.LiveService.FunctionApp.Formatting;
using EPR.LiveService.FunctionApp.Middleware;
using EPR.LiveService.FunctionApp.Notifications;
using EPR.LiveService.FunctionApp.Pages;
using EPR.LiveService.FunctionApp.Pages.Dashboard;
using EPR.LiveService.FunctionApp.Queries;
using EPR.LiveService.FunctionApp.Sql;
using FacadeAccountCreation.API.Extensions;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.UseMiddleware<FunctionAuthorizationMiddleware>();

if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING")))
{
    builder.Services.AddOpenTelemetry()
        .UseFunctionsWorkerDefaults()
        .UseAzureMonitorExporter();
}

builder.Services.AddSingleton(
    ApiConfig.FromConfiguration(
        builder.Configuration.GetSection(ApiConfig.SectionName)));

builder.Services.AddSingleton(
    ApiEndpoint.FromConfiguration(
        builder.Configuration.GetSection(ApiEndpoint.SectionName)));

builder.Services.AddSingleton(
    AuthorisationConfig.FromConfiguration(
        builder.Configuration.GetSection(AuthorisationConfig.SectionName)));

// Services & HttpClients
builder.Services.AddServicesAndHttpClients();

builder.Services.Configure<Dictionary<string, SqlTargetOptions>>(
    builder.Configuration.GetSection("SqlTargets"));

builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
builder.Services.AddSingleton<IQueryRegistry, QueryRegistry>();
builder.Services.AddSingleton<QueryResultLimit>();
builder.Services.AddSingleton<SearchLimit>();
builder.Services.AddSingleton(typeof(IPageSql<>), typeof(PageSql<>));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DashboardCache>();
builder.Services.AddSingleton<IEmailNotificationSender, GovUkNotifyEmailSender>();
builder.Services.AddSingleton<IQueryResultActionProvider, ResendInvitateEmailActionProvider>();

// The enum-to-formatter map: every QueryOutputFormat needs an entry here.
// RunQueryFunction resolves the right one via GetRequiredKeyedService rather
// than switching on the format itself.
builder.Services.AddKeyedSingleton<IQueryResultFormatter, HtmlTableFormatter>(QueryOutputFormat.Html);
builder.Services.AddKeyedSingleton<IQueryResultFormatter, AsciiTableFormatter>(QueryOutputFormat.AsciiTable);
builder.Services.AddKeyedSingleton<IQueryResultFormatter, CsvFormatter>(QueryOutputFormat.Csv);
builder.Services.AddKeyedSingleton<IQueryResultFormatter, ListFormatter>(QueryOutputFormat.List);

var app = builder.Build();
_ = app.Services.GetRequiredService<IQueryRegistry>();
// Validate the configured limits before accepting requests.
_ = app.Services.GetRequiredService<QueryResultLimit>();
_ = app.Services.GetRequiredService<SearchLimit>();

// Fail fast at startup if a QueryOutputFormat is missing its keyed registration
// above, rather than only discovering the gap on the first request for that
// format.
foreach (var format in Enum.GetValues<QueryOutputFormat>())
{
    _ = app.Services.GetRequiredKeyedService<IQueryResultFormatter>(format);
}

app.Run();

