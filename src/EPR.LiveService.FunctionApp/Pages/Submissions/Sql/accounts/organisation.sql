SELECT
  o.ReferenceNumber,
  o.Name,
  o.IsComplianceScheme
FROM dbo.Organisations o
WHERE o.ReferenceNumber = @Reference
ORDER BY o.IsDeleted, o.Id;
