-- Scheme memberships of this organisation and of its parents, because a parent's scheme
-- also reports for its subsidiaries. Ended memberships are soft-deleted.
WITH Reporters AS (
  SELECT @OrganisationId AS Id, CAST(NULL AS DATETIME2) AS LeftOn
  UNION ALL
  SELECT r.FirstOrganisationId,
    CASE WHEN COUNT(*) = COUNT(r.RelationToDate) THEN MAX(r.RelationToDate) END
  FROM dbo.OrganisationRelationships r
  WHERE r.SecondOrganisationId = @OrganisationId
  GROUP BY r.FirstOrganisationId
)
SELECT
  m.Id AS MemberId,
  m.Name AS MemberName,
  m.ReferenceNumber AS MemberReferenceNumber,
  m.IsDeleted AS MemberIsDeleted,
  cs.Name AS SchemeName,
  cs.IsDeleted AS SchemeIsDeleted,
  op.Name AS OperatorName,
  op.ReferenceNumber AS OperatorReferenceNumber,
  op.IsDeleted AS OperatorIsDeleted,
  ss.CreatedOn AS JoinedOn,
  CASE
    WHEN ss.IsDeleted = 1 THEN ss.LastUpdatedOn
    WHEN oc.IsDeleted = 1 THEN oc.LastUpdatedOn
  END AS EndedOn,
  rep.LeftOn AS LeftParentOn,
  removal.Reason AS RemovalReason,
  removal.Details AS RemovalDetails
FROM Reporters rep
  INNER JOIN dbo.Organisations m ON m.Id = rep.Id
  INNER JOIN dbo.OrganisationsConnections oc ON oc.FromOrganisationId = m.Id
  INNER JOIN dbo.SelectedSchemes ss ON ss.OrganisationConnectionId = oc.Id
  INNER JOIN dbo.ComplianceSchemes cs ON cs.Id = ss.ComplianceSchemeId
  INNER JOIN dbo.Organisations op ON op.Id = oc.ToOrganisationId
  OUTER APPLY (
    -- Only written when an operator removes the member, so most ended memberships have none.
    SELECT TOP (1) re.Name AS Reason, l.ReasonDescription AS Details
    FROM dbo.ComplianceSchemeMemberRemovalAuditLogs l
      LEFT JOIN dbo.ComplianceSchemeMemberRemovalAuditLogsReasons lr ON lr.AuditLogId = l.Id
      LEFT JOIN dbo.ComplianceSchemeMemberRemovalReasons re ON re.Id = lr.ReasonId
    WHERE ss.IsDeleted = 1
      AND l.MemberOrganisationId = oc.FromOrganisationId
      AND l.ComplianceSchemeId = ss.ComplianceSchemeId
      AND l.RemovedOn BETWEEN ss.CreatedOn AND DATEADD(MINUTE, 1, ss.LastUpdatedOn)
    ORDER BY l.RemovedOn DESC
  ) removal
-- A previous parent's scheme can't matter if the parent joined it after this organisation left.
WHERE rep.LeftOn IS NULL OR ss.CreatedOn < rep.LeftOn
ORDER BY CASE WHEN ss.IsDeleted = 0 AND oc.IsDeleted = 0 AND rep.LeftOn IS NULL THEN 0 ELSE 1 END, ss.CreatedOn DESC, ss.Id DESC;
