namespace EPR.LiveService.FunctionApp.Pages.Submissions;

public sealed class OrganisationRow
{
    public string ReferenceNumber { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsComplianceScheme { get; init; }
}
