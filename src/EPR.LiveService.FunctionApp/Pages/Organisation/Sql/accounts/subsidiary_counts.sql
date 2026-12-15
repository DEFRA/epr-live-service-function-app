-- Counts relationships, so a subsidiary that left and came back is in both.
SELECT
  COUNT(CASE WHEN r.RelationToDate IS NULL THEN 1 END) AS CurrentCount,
  COUNT(r.RelationToDate) AS EndedCount
FROM dbo.OrganisationRelationships r
WHERE r.FirstOrganisationId = @OrganisationId;
