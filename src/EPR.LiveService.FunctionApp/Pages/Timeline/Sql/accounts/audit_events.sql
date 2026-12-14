-- Audit rows for everyone in the organisation, or for one person if @PersonId is given.
-- Some events are saved with no organisation or acting user, so this also matches on
-- the IDs of the people, users, connections and enrolments involved.
WITH Connections AS (
  SELECT c.Id, c.PersonId, p.UserId
  FROM dbo.PersonOrganisationConnections c
    INNER JOIN dbo.Persons p ON p.Id = c.PersonId
  WHERE c.OrganisationId = @OrganisationId
    AND (@PersonId IS NULL OR c.PersonId = @PersonId)
),
Actions AS (
  SELECT DISTINCT al.[Timestamp], al.UserId
  FROM dbo.AuditLogs al
  WHERE al.Entity IN ('Person', 'User', 'PersonOrganisationConnection', 'Enrolment',
                      'ApprovedPersonEnrolment', 'DelegatedPersonEnrolment', 'RegulatorComment')
    AND (
      (@PersonId IS NULL AND al.OrganisationId = @OrganisationExternalId)
      OR (al.Entity = 'Person' AND al.InternalId IN (SELECT PersonId FROM Connections))
      OR (al.Entity = 'User' AND al.InternalId IN (SELECT UserId FROM Connections))
      OR (al.Entity = 'PersonOrganisationConnection' AND al.InternalId IN (SELECT Id FROM Connections))
      -- A removed person's enrolment no longer exists, so match on the connection it recorded.
      OR (al.Entity = 'Enrolment'
          AND TRY_CAST(JSON_VALUE(COALESCE(al.NewValues, al.OldValues), '$.ConnectionId') AS INT)
              IN (SELECT Id FROM Connections))
    )
)
-- Rows saved together share a timestamp and acting user, so this returns whole actions.
SELECT
  al.Id,
  al.[Timestamp],
  al.UserId,
  al.Entity,
  al.Operation,
  al.InternalId,
  al.OldValues,
  al.NewValues,
  actor.FirstName AS ActorFirstName,
  actor.LastName AS ActorLastName,
  actor.Email AS ActorEmail,
  actor.OrganisationName AS ActorOrganisation
FROM dbo.AuditLogs al
  INNER JOIN Actions a
    ON a.[Timestamp] = al.[Timestamp]
    AND (a.UserId = al.UserId OR (a.UserId IS NULL AND al.UserId IS NULL))
  OUTER APPLY (
    SELECT TOP (1) p.FirstName, p.LastName, p.Email, o.Name AS OrganisationName
    FROM dbo.Users u
      INNER JOIN dbo.Persons p ON p.UserId = u.Id
      LEFT JOIN dbo.PersonOrganisationConnections c ON c.PersonId = p.Id
      LEFT JOIN dbo.Organisations o ON o.Id = c.OrganisationId
    WHERE u.UserId = al.UserId
      -- Everyone who hasn't accepted an invitation shares this ID.
      AND al.UserId <> '00000000-0000-0000-0000-000000000000'
    -- A deleted user can share a sign-in ID with a live one, if they signed up again.
    -- Prefer whoever belongs to the organisation the event was saved against.
    ORDER BY
      CASE WHEN o.ExternalId = al.OrganisationId THEN 0 ELSE 1 END,
      p.IsDeleted,
      p.Id
  ) actor
ORDER BY al.[Timestamp] DESC, al.Id
OPTION (RECOMPILE);
