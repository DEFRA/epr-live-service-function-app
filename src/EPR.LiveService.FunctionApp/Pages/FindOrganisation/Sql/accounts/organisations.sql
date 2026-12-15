-- One extra row tells the page there are more matches than it can list.
SELECT TOP (@MaxResults + 1)
  o.ExternalId,
  o.ReferenceNumber,
  o.Name,
  o.CompaniesHouseNumber,
  n.Name AS Nation,
  o.IsDeleted
FROM dbo.Organisations o
  LEFT JOIN dbo.Nations n ON n.Id = o.NationId
WHERE
  (
    o.ReferenceNumber = @Term
    OR o.CompaniesHouseNumber = @Term
    OR o.ExternalId = TRY_CONVERT(UNIQUEIDENTIFIER, @Term)
    OR o.Name LIKE '%' + REPLACE(REPLACE(REPLACE(REPLACE(@Term,
      '\', '\\'), '%', '\%'), '_', '\_'), '[', '\[') + '%' ESCAPE '\'
  )
  -- Created by the manual account deletion script. It isn't a real organisation.
  AND NOT (o.Name = 'System Organisation' AND o.OrganisationTypeId = 0)
ORDER BY o.IsDeleted, o.Name, o.Id
OPTION (RECOMPILE);
