namespace EPR.LiveService.FunctionApp.Pages.Dashboard;

/// <summary>
/// An organisation on one of the lists.
/// </summary>
public abstract class ListRow
{
    public string GroupName { get; init; } = string.Empty;
    public string ReferenceNumber { get; init; } = string.Empty;

    /// <summary>
    /// Empty if the reference number in the file doesn't match an organisation.
    /// </summary>
    public string? Name { get; init; }
    public string? CurrentScheme { get; init; }
}

public abstract class RegisteredRow : ListRow
{
    public string? RegistrationSentBy { get; init; }
}

public sealed class MissingRegistrationRow : RegisteredRow;

public sealed class MissingPackagingRow : RegisteredRow;

public sealed class NeverRegisteredRow : ListRow;
