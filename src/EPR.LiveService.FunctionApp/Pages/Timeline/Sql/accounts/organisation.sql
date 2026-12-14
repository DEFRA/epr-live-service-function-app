SELECT
  o.Id,
  o.ExternalId,
  o.ReferenceNumber,
  o.Name,
  o.IsDeleted,
  o.LastUpdatedOn
FROM dbo.Organisations o
WHERE o.ReferenceNumber = @Reference
ORDER BY o.IsDeleted, o.Id;
