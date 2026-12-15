namespace EPR.LiveService.FunctionApp.Pages.Subsidiaries;

public sealed class UserRow
{
    public int UserId { get; init; }
    public Guid? SignInId { get; init; }
    public string? FirstName { get; init; }
    public string? LastName { get; init; }
    public string? Email { get; init; }
    public string? OrganisationName { get; init; }
    public bool? IsOperator { get; init; }

    /// <summary>
    /// They no longer have access to the organisation.
    /// </summary>
    public bool IsPast { get; init; }
}
