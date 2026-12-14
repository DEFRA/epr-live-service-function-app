-- One row for each person and organisation. The joins to Users and Enrolments are
-- outer joins so that removed people are still found.
-- One extra row tells the page there are more matches than it can list.
DECLARE @Pattern NVARCHAR(1000) = '%' + REPLACE(REPLACE(REPLACE(REPLACE(@Term,
  '\', '\\'), '%', '\%'), '_', '\_'), '[', '\[') + '%';

SELECT TOP (@MaxResults + 1)
  p.ExternalId,
  p.FirstName,
  p.LastName,
  p.Email,
  o.Name AS OrganisationName,
  o.ReferenceNumber,
  o.IsDeleted AS OrganisationIsDeleted,
  p.IsDeleted AS PersonIsDeleted,
  u.IsDeleted AS UserIsDeleted,
  c.IsDeleted AS ConnectionIsDeleted,
  e.EnrolmentCount,
  e.LiveEnrolmentCount,
  e.LiveInvitedEnrolmentCount
FROM dbo.Persons p
  INNER JOIN dbo.PersonOrganisationConnections c ON c.PersonId = p.Id
  INNER JOIN dbo.Organisations o ON o.Id = c.OrganisationId
  LEFT JOIN dbo.Users u ON u.Id = p.UserId
  CROSS APPLY (
    SELECT
      COUNT(*) AS EnrolmentCount,
      COUNT(CASE WHEN en.IsDeleted = 0 THEN 1 END) AS LiveEnrolmentCount,
      COUNT(CASE WHEN en.IsDeleted = 0 AND en.EnrolmentStatusId = 5 THEN 1 END) AS LiveInvitedEnrolmentCount
    FROM dbo.Enrolments en
    WHERE en.ConnectionId = c.Id
  ) e
WHERE
  (
    p.Email LIKE @Pattern ESCAPE '\'
    OR u.Email LIKE @Pattern ESCAPE '\'
    -- Data fixes rename name@example.com to name_isdeleted@example.com.
    OR REPLACE(p.Email, '_isdeleted@', '@') LIKE @Pattern ESCAPE '\'
    OR REPLACE(u.Email, '_isdeleted@', '@') LIKE @Pattern ESCAPE '\'
    OR CONCAT(p.FirstName, ' ', p.LastName) LIKE @Pattern ESCAPE '\'
  )
  -- Created by the manual account deletion script. It isn't a real organisation.
  AND NOT (o.Name = 'System Organisation' AND o.OrganisationTypeId = 0)
ORDER BY
  CASE WHEN p.IsDeleted = 0 AND o.IsDeleted = 0 AND c.IsDeleted = 0 AND e.LiveEnrolmentCount > 0 THEN 0 ELSE 1 END,
  p.Email, p.Id, c.Id
OPTION (RECOMPILE);
