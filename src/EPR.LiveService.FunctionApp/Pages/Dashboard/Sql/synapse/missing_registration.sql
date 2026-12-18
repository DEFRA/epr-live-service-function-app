-- Producers of one size registered last year that aren't in any file submitted for this year, with who
-- registered them. Uses the same rules as registration.sql, so it matches the count on the page.
WITH Subs AS (
  SELECT SubmissionId,
    MAX(OrganisationId) AS SenderId,
    MAX(NULLIF(TRIM(ComplianceSchemeId), '')) AS SchemeId,
    TRY_CAST(RIGHT(TRIM(MAX(SubmissionPeriod)), 4) AS INT) AS RegistrationYear
  FROM rpd.Submissions
  WHERE SubmissionType = 'Registration'
  GROUP BY SubmissionId
),
-- Each load reads some events again, so the same event can have several rows.
Ev AS (
  SELECT e.SubmissionEventId,
    MAX(e.SubmissionId) AS SubmissionId,
    MAX(e.Type) AS Type,
    MAX(NULLIF(TRIM(e.Decision), '')) AS Decision,
    MAX(NULLIF(TRIM(e.FileId), '')) AS FileId,
    MIN(CONVERT(DATETIME2, LEFT(e.Created, 23))) AS CreatedOn
  FROM rpd.SubmissionEvents e
    INNER JOIN Subs s ON s.SubmissionId = e.SubmissionId
  WHERE s.RegistrationYear IN (@Year, @Year - 1)
    AND e.Type IN ('Submitted', 'RegulatorRegistrationDecision')
  GROUP BY e.SubmissionEventId
),
Files AS (
  SELECT SubmissionId, FileId, MIN(CreatedOn) AS SubmittedOn
  FROM Ev
  WHERE Type = 'Submitted' AND FileId IS NOT NULL
  GROUP BY SubmissionId, FileId
),
Cancelled AS (
  SELECT DISTINCT SubmissionId
  FROM Ev
  WHERE Decision = 'Cancelled'
),
-- A decision saved without a file ID applies to the last file submitted before it.
MatchedDecisions AS (
  SELECT e.SubmissionEventId, e.SubmissionId, e.CreatedOn,
    COALESCE(e.Decision, 'No decision given') AS Decision,
    COALESCE(e.FileId, f.FileId) AS FileId,
    ROW_NUMBER() OVER (PARTITION BY e.SubmissionEventId ORDER BY f.SubmittedOn DESC, f.FileId DESC) AS MatchNumber
  FROM Ev e
    LEFT JOIN Files f ON e.FileId IS NULL AND f.SubmissionId = e.SubmissionId AND f.SubmittedOn <= e.CreatedOn
  WHERE e.Type = 'RegulatorRegistrationDecision'
),
FileDecisions AS (
  SELECT SubmissionId, FileId, Decision, CreatedOn,
    CASE WHEN Decision IN ('Accepted', 'Approved') THEN 1 ELSE 0 END AS IsAccepted,
    ROW_NUMBER() OVER (PARTITION BY SubmissionId, FileId ORDER BY CreatedOn DESC, SubmissionEventId DESC) AS NewestFirst
  FROM MatchedDecisions
  WHERE MatchNumber = 1
),
RankedFiles AS (
  SELECT f.SubmissionId, f.FileId, COALESCE(d.IsAccepted, 0) AS IsAccepted,
    -- The accepted file that counts is the one decided last, not the one submitted last.
    ROW_NUMBER() OVER (PARTITION BY f.SubmissionId, COALESCE(d.IsAccepted, 0)
      ORDER BY d.CreatedOn DESC, f.SubmittedOn DESC) AS LastDecidedFirst
  FROM Files f
    LEFT JOIN FileDecisions d ON d.SubmissionId = f.SubmissionId AND d.FileId = f.FileId AND d.NewestFirst = 1
),
FileNames AS (
  SELECT DISTINCT FileId, FileName
  FROM rpd.cosmos_file_metadata
  WHERE FileType = 'CompanyDetails'
),
FileRows AS (
  SELECT DISTINCT s.RegistrationYear, s.SchemeId,
    COALESCE(cs.Name, sender.Name, 'Sender not found') AS SentBy,
    CASE WHEN s.SchemeId IS NOT NULL OR sender.IsComplianceScheme = 1 THEN 1 ELSE 0 END AS IsFromAScheme,
    CASE WHEN c.SubmissionId IS NULL AND r.IsAccepted = 1 AND r.LastDecidedFirst = 1 THEN 1 ELSE 0 END AS IsAccepted,
    CAST(d.organisation_id AS NVARCHAR(50)) AS ProducerReference,
    NULLIF(TRIM(d.subsidiary_id), '') AS SubsidiaryReference,
    UPPER(TRIM(d.organisation_size)) AS Size
  FROM RankedFiles r
    INNER JOIN Subs s ON s.SubmissionId = r.SubmissionId
    INNER JOIN FileNames n ON n.FileId = r.FileId
    INNER JOIN rpd.CompanyDetails d ON d.FileName = n.FileName
    LEFT JOIN Cancelled c ON c.SubmissionId = r.SubmissionId
    LEFT JOIN rpd.Organisations sender ON sender.ExternalId = s.SenderId
    LEFT JOIN rpd.ComplianceSchemes cs ON cs.ExternalId = s.SchemeId
  -- A direct producer reports for itself and its subsidiaries, with its own reference number in organisation_id.
  -- Rows with any other organisation_id are left out.
  WHERE sender.ExternalId IS NULL
    OR sender.IsComplianceScheme = 1
    OR sender.ReferenceNumber = CAST(d.organisation_id AS NVARCHAR(50))
),
ThisYear AS (
  SELECT ProducerReference AS ReferenceNumber
  FROM FileRows
  WHERE RegistrationYear = @Year
  UNION
  SELECT SubsidiaryReference
  FROM FileRows
  WHERE RegistrationYear = @Year AND SubsidiaryReference IS NOT NULL
),
LastYear AS (
  SELECT DISTINCT ProducerReference AS ReferenceNumber, SchemeId, SentBy, IsFromAScheme
  FROM FileRows
  WHERE RegistrationYear = @Year - 1 AND IsAccepted = 1 AND SubsidiaryReference IS NULL AND Size = @Size
),
Members AS (
  SELECT DISTINCT oc.FromOrganisationId AS OrganisationId, cs.ExternalId AS SchemeId, cs.Name AS SchemeName
  FROM rpd.OrganisationsConnections oc
    INNER JOIN rpd.SelectedSchemes ss ON ss.OrganisationConnectionId = oc.Id
    INNER JOIN rpd.ComplianceSchemes cs ON cs.Id = ss.ComplianceSchemeId
  WHERE oc.IsDeleted = 0 AND ss.IsDeleted = 0
),
CurrentSchemes AS (
  SELECT OrganisationId,
    STRING_AGG(SchemeName, '; ') WITHIN GROUP (ORDER BY SchemeName) AS CurrentScheme,
    MAX(CASE WHEN SchemeId = @Scheme THEN 1 ELSE 0 END) AS IsInChosenScheme
  FROM Members
  GROUP BY OrganisationId
),
Senders AS (
  SELECT ReferenceNumber,
    STRING_AGG(SentBy, '; ') WITHIN GROUP (ORDER BY SentBy) AS RegistrationSentBy,
    MAX(IsFromAScheme) AS IsFromAScheme
  FROM LastYear
  GROUP BY ReferenceNumber
),
StillInThatScheme AS (
  SELECT DISTINCT l.ReferenceNumber
  FROM LastYear l
    INNER JOIN rpd.Organisations o ON o.ReferenceNumber = l.ReferenceNumber
    INNER JOIN Members m ON m.OrganisationId = o.Id AND m.SchemeId = l.SchemeId
)
SELECT DISTINCT
  CASE
    WHEN l.IsFromAScheme = 0 THEN 'Direct'
    WHEN still.ReferenceNumber IS NOT NULL THEN 'Same scheme'
    WHEN m.OrganisationId IS NULL THEN 'No scheme'
    ELSE 'Other scheme'
  END AS GroupName,
  l.ReferenceNumber,
  o.Name,
  m.CurrentScheme,
  l.RegistrationSentBy
FROM Senders l
  INNER JOIN rpd.Organisations o ON o.ReferenceNumber = l.ReferenceNumber
  LEFT JOIN StillInThatScheme still ON still.ReferenceNumber = l.ReferenceNumber
  LEFT JOIN ThisYear t ON t.ReferenceNumber = l.ReferenceNumber
  LEFT JOIN CurrentSchemes m ON m.OrganisationId = o.Id
WHERE t.ReferenceNumber IS NULL
  AND o.IsDeleted = 0
  AND COALESCE(o.IsComplianceScheme, 0) = 0
  AND NOT EXISTS (
    SELECT 1
    FROM rpd.OrganisationRelationships r
    WHERE r.SecondOrganisationId = o.Id AND r.RelationToDate IS NULL
  )
  AND (
    @Scheme IS NULL
    OR m.IsInChosenScheme = 1
    OR (@Scheme = 'any' AND m.OrganisationId IS NOT NULL)
    OR (@Scheme = 'none' AND m.OrganisationId IS NULL)
  )
  AND (
    @Term IS NULL
    OR l.ReferenceNumber = @Term
    OR CHARINDEX(@Term, o.Name) > 0
  )
ORDER BY o.Name, l.ReferenceNumber
