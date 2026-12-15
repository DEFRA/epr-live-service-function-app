using System.Net;
using EPR.LiveService.FunctionApp.Formatting;
using Microsoft.Azure.Functions.Worker.Http;

namespace EPR.LiveService.FunctionApp.Pages;

public static class PageResponses
{
    public static async Task<HttpResponseData> HtmlPageAsync(
        this HttpRequestData request,
        string html,
        HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var response = request.CreateResponse(statusCode);
        response.Headers.Add("Content-Type", "text/html; charset=utf-8");
        response.Headers.Add("Cache-Control", "no-store");
        // Not no-referrer: browsers then send "Origin: null" when a form on the page is posted,
        // and Azure's sign-in can reject that with a 403.
        response.Headers.Add("Referrer-Policy", "same-origin");
        await response.WriteStringAsync(html);
        return response;
    }

    public static Task<HttpResponseData> MessagePageAsync(
        this HttpRequestData request,
        HttpStatusCode statusCode,
        string title,
        string message) =>
        request.HtmlPageAsync(
            TemplateRenderer.Render("Message.sbn", new { Title = title, Message = message }),
            statusCode);

    /// <summary>
    /// Sends the browser on with a GET, including after a form POST.
    /// </summary>
    public static HttpResponseData SeeOther(this HttpRequestData request, string location)
    {
        var response = request.CreateResponse(HttpStatusCode.SeeOther);
        response.Headers.Add("Location", location);
        response.Headers.Add("Cache-Control", "no-store");
        response.Headers.Add("Referrer-Policy", "no-referrer");
        return response;
    }
}
