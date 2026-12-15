-- Parents this organisation has, or used to have. Ended relationships stay in the table.
SELECT
  p.Id,
  p.Name,
  p.ReferenceNumber,
  p.IsDeleted,
  r.RelationFromDate,
  r.RelationToDate
FROM dbo.OrganisationRelationships r
  INNER JOIN dbo.Organisations p ON p.Id = r.FirstOrganisationId
WHERE r.SecondOrganisationId = @OrganisationId
ORDER BY CASE WHEN r.RelationToDate IS NULL THEN 0 ELSE 1 END, r.RelationToDate DESC, r.Id DESC;
