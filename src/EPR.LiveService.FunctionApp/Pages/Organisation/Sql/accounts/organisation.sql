SELECT
  o.Id,
  o.ExternalId,
  o.ReferenceNumber,
  o.Name,
  o.CompaniesHouseNumber,
  o.IsComplianceScheme,
  o.IsDeleted,
  o.SubBuildingName,
  o.BuildingName,
  o.BuildingNumber,
  o.Street,
  o.Locality,
  o.DependentLocality,
  o.Town,
  o.County,
  o.Postcode,
  o.Country,
  t.Name AS OrganisationType,
  n.Name AS Nation
FROM dbo.Organisations o
  LEFT JOIN dbo.OrganisationTypes t ON t.Id = o.OrganisationTypeId
  LEFT JOIN dbo.Nations n ON n.Id = o.NationId
WHERE o.ReferenceNumber = @Reference
ORDER BY o.IsDeleted, o.Id;
