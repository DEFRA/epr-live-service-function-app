namespace EPR.LiveService.FunctionApp.Pages.Timeline;

public enum TimelineEntryKind
{
    AccountCreated,
    Invited,
    InvitedAgain,
    InvitationAccepted,
    Nominated,
    NominationAccepted,
    EnrolmentStatusChanged,
    RoleChanged,
    Removed,
    RemovedByRegulator,
    RoleApplicationRejected,
    OrganisationApplicationRejected,
    OrganisationDeleted,
    ManualDeletion,
    ManualDeletionRolledBack,
    Other
}

/// <summary>
/// One action. <see cref="AuditEvents"/> is the evidence for it.
/// </summary>
public sealed record TimelineEntry
{
    public required DateTimeOffset Timestamp { get; init; }
    public required TimelineEntryKind Kind { get; init; }
    public required string Title { get; init; }
    public IReadOnlyList<string> Details { get; init; } = [];
    public string Actor { get; init; } = "Not recorded";
    public IReadOnlyList<AuditEvent> AuditEvents { get; init; } = [];

    /// <summary>
    /// People whose access this action ended.
    /// </summary>
    public IReadOnlyList<int> RemovedPersonIds { get; init; } = [];

    public bool EndedAccess => Kind is TimelineEntryKind.Removed
        or TimelineEntryKind.RemovedByRegulator
        or TimelineEntryKind.OrganisationApplicationRejected
        or TimelineEntryKind.OrganisationDeleted
        or TimelineEntryKind.ManualDeletion;
}
