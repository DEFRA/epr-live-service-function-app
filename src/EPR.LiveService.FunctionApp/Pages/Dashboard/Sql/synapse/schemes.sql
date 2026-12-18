-- Compliance schemes to filter the lists by.
SELECT DISTINCT cs.ExternalId, cs.Name
FROM rpd.ComplianceSchemes cs
WHERE cs.IsDeleted = 0
ORDER BY cs.Name, cs.ExternalId
