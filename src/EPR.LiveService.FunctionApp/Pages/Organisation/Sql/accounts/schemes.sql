-- Schemes this organisation operates. The Companies House number finds schemes with no members.
SELECT
  cs.ExternalId,
  cs.Name,
  n.Name AS Nation,
  cs.IsDeleted,
  (
    SELECT COUNT(DISTINCT oc.FromOrganisationId)
    FROM dbo.SelectedSchemes ss
      INNER JOIN dbo.OrganisationsConnections oc ON oc.Id = ss.OrganisationConnectionId
    WHERE ss.ComplianceSchemeId = cs.Id
      AND oc.ToOrganisationId = @OrganisationId
      AND ss.IsDeleted = 0
      AND oc.IsDeleted = 0
  ) AS CurrentMembers
FROM dbo.ComplianceSchemes cs
  LEFT JOIN dbo.Nations n ON n.Id = cs.NationId
WHERE EXISTS (
    SELECT 1 FROM dbo.Organisations o
    WHERE o.Id = @OrganisationId AND o.IsComplianceScheme = 1 AND o.CompaniesHouseNumber = cs.CompaniesHouseNumber
  )
  OR EXISTS (
    SELECT 1 FROM dbo.SelectedSchemes ss
      INNER JOIN dbo.OrganisationsConnections oc ON oc.Id = ss.OrganisationConnectionId
    WHERE ss.ComplianceSchemeId = cs.Id AND oc.ToOrganisationId = @OrganisationId
  )
ORDER BY cs.IsDeleted, cs.Name, cs.Id;
