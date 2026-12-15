-- Parents this organisation has, or used to have. Ended relationships stay in the table.
SELECT
  p.Id,
  p.Name,
  p.ReferenceNumber,
  p.IsDeleted,
  CAST(CASE WHEN EXISTS (
    SELECT 1 FROM dbo.OrganisationRelationships g
    WHERE g.SecondOrganisationId = p.Id AND g.RelationToDate IS NULL
  ) THEN 1 ELSE 0 END AS BIT) AS IsSubsidiary,
  r.RelationFromDate,
  r.RelationToDate
FROM dbo.OrganisationRelationships r
  INNER JOIN dbo.Organisations p ON p.Id = r.FirstOrganisationId
WHERE r.SecondOrganisationId = @OrganisationId
ORDER BY CASE WHEN r.RelationToDate IS NULL THEN 0 ELSE 1 END, r.RelationToDate DESC, r.Id DESC;
