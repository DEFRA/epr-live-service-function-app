-- One row for each enrolment, and one row with no enrolment for a removed person.
-- A normal removal deletes the enrolment, so an inner join would hide them.
SELECT
  c.Id AS ConnectionId,
  c.PersonRoleId,
  c.IsDeleted AS ConnectionIsDeleted,
  p.ExternalId AS PersonExternalId,
  p.FirstName,
  p.LastName,
  p.Email,
  p.IsDeleted AS PersonIsDeleted,
  u.IsDeleted AS UserIsDeleted,
  e.Id AS EnrolmentId,
  e.ServiceRoleId,
  e.EnrolmentStatusId,
  e.IsDeleted AS EnrolmentIsDeleted
FROM dbo.PersonOrganisationConnections c
  INNER JOIN dbo.Persons p ON p.Id = c.PersonId
  LEFT JOIN dbo.Users u ON u.Id = p.UserId
  LEFT JOIN dbo.Enrolments e ON e.ConnectionId = c.Id
WHERE c.OrganisationId = @OrganisationId
ORDER BY c.Id, e.Id;
