namespace EPR.LiveService.FunctionApp.Pages;

public static class PageLinks
{
    public static string Organisation(string reference, Guid? personExternalId = null)
    {
        var path = $"/api/organisations/{Uri.EscapeDataString(reference)}";
        return personExternalId is null
            ? path
            : $"{path}?person={personExternalId}#person-{personExternalId}";
    }

    /// <summary>
    /// Opens the query with the email address filled in. It goes after the # because
    /// browsers don't send that part to the server, so it can't be logged.
    /// </summary>
    public static string InvitationDetails(string email) =>
        $"/api/query/invitation_details#Email={Uri.EscapeDataString(email)}";

    public static string Members(string reference, Guid? schemeExternalId = null)
    {
        var path = $"/api/organisations/{Uri.EscapeDataString(reference)}/members";
        return schemeExternalId is null ? path : $"{path}?scheme={schemeExternalId}";
    }

    /// <summary>
    /// Opens the query for everything an organisation sent, with its reference number filled in.
    /// </summary>
    public static string SubmissionEvents(string reference) =>
        $"/api/query/submission_events#ReferenceNumber={Uri.EscapeDataString(reference)}";

    public static string Submissions(string reference) =>
        $"/api/organisations/{Uri.EscapeDataString(reference)}/submissions";

    public static string Subsidiaries(string reference) =>
        $"/api/organisations/{Uri.EscapeDataString(reference)}/subsidiaries";

    public static string Timeline(string reference, Guid? personExternalId = null)
    {
        var path = $"/api/organisations/{Uri.EscapeDataString(reference)}/timeline";
        return personExternalId is null ? path : $"{path}?person={personExternalId}";
    }
}
