-- The people who added or changed the relationships, with a row for each organisation
-- they belong to, or used to. The audit log has sign-in IDs, and relationships have internal IDs.
SELECT
  u.Id AS UserId,
  u.UserId AS SignInId,
  p.FirstName,
  p.LastName,
  p.Email,
  o.Name AS OrganisationName,
  o.IsComplianceScheme AS IsOperator,
  -- A normal removal deletes the enrolment and leaves the connection.
  CAST(CASE
    WHEN u.IsDeleted = 0 AND p.IsDeleted = 0 AND c.IsDeleted = 0
      AND EXISTS (SELECT 1 FROM dbo.Enrolments e WHERE e.ConnectionId = c.Id AND e.IsDeleted = 0) THEN 0
    ELSE 1
  END AS BIT) AS IsPast
FROM dbo.Users u
  INNER JOIN dbo.Persons p ON p.UserId = u.Id
  LEFT JOIN dbo.PersonOrganisationConnections c ON c.PersonId = p.Id
  LEFT JOIN dbo.Organisations o ON o.Id = c.OrganisationId
WHERE u.UserId IN @SignInIds
  OR u.Id IN @UserIds
ORDER BY u.IsDeleted, p.IsDeleted, p.Id, c.Id;
