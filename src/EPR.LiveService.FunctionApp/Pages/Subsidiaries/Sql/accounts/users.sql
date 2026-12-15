-- The people who added or changed the relationships, with a row for each organisation
-- they belong to. The audit log has sign-in IDs, and relationships have internal IDs.
SELECT
  u.Id AS UserId,
  u.UserId AS SignInId,
  p.FirstName,
  p.LastName,
  p.Email,
  o.Name AS OrganisationName,
  o.IsComplianceScheme AS IsOperator
FROM dbo.Users u
  INNER JOIN dbo.Persons p ON p.UserId = u.Id
  LEFT JOIN dbo.PersonOrganisationConnections c ON c.PersonId = p.Id
  LEFT JOIN dbo.Organisations o ON o.Id = c.OrganisationId
WHERE u.UserId IN @SignInIds
  OR u.Id IN @UserIds
ORDER BY u.IsDeleted, p.IsDeleted, p.Id, c.Id;
