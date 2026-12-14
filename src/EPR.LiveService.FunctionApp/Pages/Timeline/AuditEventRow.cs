namespace EPR.LiveService.FunctionApp.Pages.Timeline;

public sealed class AuditEventRow
{
    public long Id { get; init; }
    public DateTimeOffset Timestamp { get; init; }
    public Guid? UserId { get; init; }
    public string Entity { get; init; } = string.Empty;
    public string Operation { get; init; } = string.Empty;
    public int? InternalId { get; init; }
    public string? OldValues { get; init; }
    public string? NewValues { get; init; }
    public string? ActorFirstName { get; init; }
    public string? ActorLastName { get; init; }
    public string? ActorEmail { get; init; }
    public string? ActorOrganisation { get; init; }
}
