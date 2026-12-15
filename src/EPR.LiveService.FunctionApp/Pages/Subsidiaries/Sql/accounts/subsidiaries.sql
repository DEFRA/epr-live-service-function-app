-- LastUpdatedByOrganisationId is the parent, even when a compliance scheme operator
-- uploaded the file. Who added the subsidiary is only in the audit log.
WITH Added AS (
  SELECT al.InternalId, MIN(al.UserId) AS UserId
  FROM dbo.AuditLogs al
  WHERE al.Entity = 'OrganisationRelationship' AND al.Operation = 'Added'
  GROUP BY al.InternalId
)
SELECT
  s.Name,
  s.ReferenceNumber,
  s.CompaniesHouseNumber,
  s.IsDeleted,
  CAST(CASE WHEN EXISTS (
    SELECT 1 FROM dbo.PersonOrganisationConnections c WHERE c.OrganisationId = s.Id
  ) THEN 1 ELSE 0 END AS BIT) AS HasPeople,
  r.RelationFromDate,
  r.RelationToDate,
  r.RelationExpiryReason,
  lc.ReasonsForLeaving AS LeaverReason,
  r.OrganisationChangeReason,
  a.UserId AS AddedBySignInId,
  r.LastUpdatedById AS LastChangedByUserId
FROM dbo.OrganisationRelationships r
  INNER JOIN dbo.Organisations s ON s.Id = r.SecondOrganisationId
  LEFT JOIN dbo.LeaverCodes lc ON lc.Id = r.LeaverCodeId
  LEFT JOIN Added a ON a.InternalId = r.Id
WHERE r.FirstOrganisationId = @OrganisationId
  AND (
    @Term IS NULL
    OR s.ReferenceNumber = @Term
    OR s.CompaniesHouseNumber = @Term
    OR s.Name LIKE '%' + REPLACE(REPLACE(REPLACE(REPLACE(@Term,
      '\', '\\'), '%', '\%'), '_', '\_'), '[', '\[') + '%' ESCAPE '\'
  )
ORDER BY CASE WHEN r.RelationToDate IS NULL THEN 0 ELSE 1 END, s.Name, r.RelationToDate DESC, r.Id
OPTION (RECOMPILE);
