namespace EPR.LiveService.FunctionApp.Accounts;

public static class RemovalReasons
{
    /// <summary>
    /// Why an operator removed a member. Nothing is recorded if the membership ended another way.
    /// </summary>
    public static string Describe(string? reason, string? details)
    {
        var parts = new[] { reason, details }.Where(part => !string.IsNullOrWhiteSpace(part)).ToArray();
        return parts.Length == 0 ? "Not recorded" : string.Join(": ", parts);
    }
}
