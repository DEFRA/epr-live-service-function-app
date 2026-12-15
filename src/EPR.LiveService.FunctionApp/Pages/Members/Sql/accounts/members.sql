-- One row for each membership. Ended memberships are soft-deleted.
SELECT
  m.Name,
  m.ReferenceNumber,
  m.CompaniesHouseNumber,
  m.IsDeleted,
  cs.Name AS SchemeName,
  ss.CreatedOn AS JoinedOn,
  CASE
    WHEN ss.IsDeleted = 1 THEN ss.LastUpdatedOn
    WHEN oc.IsDeleted = 1 THEN oc.LastUpdatedOn
  END AS EndedOn,
  removal.Reason AS RemovalReason,
  removal.Details AS RemovalDetails
FROM dbo.OrganisationsConnections oc
  INNER JOIN dbo.SelectedSchemes ss ON ss.OrganisationConnectionId = oc.Id
  INNER JOIN dbo.ComplianceSchemes cs ON cs.Id = ss.ComplianceSchemeId
  INNER JOIN dbo.Organisations m ON m.Id = oc.FromOrganisationId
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
WHERE oc.ToOrganisationId = @OrganisationId
  AND (@SchemeExternalId IS NULL OR cs.ExternalId = @SchemeExternalId)
  AND (
    @Term IS NULL
    OR m.ReferenceNumber = @Term
    OR m.CompaniesHouseNumber = @Term
    OR m.Name LIKE '%' + REPLACE(REPLACE(REPLACE(REPLACE(@Term,
      '\', '\\'), '%', '\%'), '_', '\_'), '[', '\[') + '%' ESCAPE '\'
  )
ORDER BY CASE WHEN ss.IsDeleted = 0 AND oc.IsDeleted = 0 THEN 0 ELSE 1 END, m.Name, ss.CreatedOn DESC, ss.Id
OPTION (RECOMPILE);
