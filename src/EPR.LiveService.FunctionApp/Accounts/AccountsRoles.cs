namespace EPR.LiveService.FunctionApp.Accounts;

/// <summary>
/// Ids and keys from the accounts database's lookup tables.
/// </summary>
public static class EnrolmentStatusIds
{
    public const int Enrolled = 1;
    public const int Pending = 2;
    public const int Approved = 3;
    public const int Rejected = 4;
    public const int Invited = 5;
    public const int OnHold = 6;
    public const int Nominated = 7;

    public static string Name(int? id) => id switch
    {
        Enrolled => "Enrolled",
        Pending => "Pending",
        Approved => "Approved",
        Rejected => "Rejected",
        Invited => "Invited",
        OnHold => "On hold",
        Nominated => "Nominated",
        _ => $"status {id?.ToString() ?? "unknown"}"
    };
}

public static class ServiceRoleIds
{
    public const int PackagingBasicUser = 3;

    public static string Name(int? id) => id switch
    {
        1 => "approved person",
        2 => "delegated person",
        PackagingBasicUser => "basic user",
        4 => "regulator admin",
        5 => "regulator basic user",
        6 => "local authority payment administrator",
        7 => "local authority payment basic user",
        8 => "reprocessor or exporter approved person",
        9 => "reprocessor or exporter delegated person",
        10 => "reprocessor or exporter basic user",
        11 => "reprocessor or exporter admin user",
        12 => "reprocessor or exporter standard user",
        _ => $"role {id?.ToString() ?? "unknown"}"
    };

    public static bool IsApprovedPerson(int id) => id is 1 or 8;

    public static bool IsDelegatedPerson(int id) => id is 2 or 9;
}

public static class PersonRoleIds
{
    public const int Admin = 1;
    public const int Employee = 2;
    public const int Member = 3;
}
