namespace EPR.LiveService.FunctionApp.Accounts;

public static class PersonNames
{
    /// <summary>
    /// Empty for someone who was invited and hasn't accepted, because we only know their email address.
    /// </summary>
    public static string Full(string? firstName, string? lastName) => $"{firstName} {lastName}".Trim();

    public static string FullOrEmail(string? firstName, string? lastName, string? email)
    {
        var name = Full(firstName, lastName);
        return name.Length > 0 ? name : email ?? string.Empty;
    }
}
