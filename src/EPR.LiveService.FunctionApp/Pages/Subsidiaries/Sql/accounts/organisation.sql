SELECT
  o.Id,
  o.ReferenceNumber,
  o.Name
FROM dbo.Organisations o
WHERE o.ReferenceNumber = @Reference
ORDER BY o.IsDeleted, o.Id;
