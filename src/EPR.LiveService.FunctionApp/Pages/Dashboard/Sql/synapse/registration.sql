-- Producers of one size, and how far their registration for the year has got. Returns two sets of counts:
-- everyone accepted this year, and everyone accepted last year by what has happened this year.
-- dbo.t_submitted_pom_org_file_status has similar statuses, but is only rebuilt overnight.
WITH Subs AS (
  SELECT SubmissionId,
    MAX(OrganisationId) AS SenderId,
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
    AND e.Type IN ('Submitted', 'RegistrationApplicationSubmitted', 'RegulatorRegistrationDecision')
  GROUP BY e.SubmissionEventId
),
Files AS (
  SELECT SubmissionId, FileId, MIN(CreatedOn) AS SubmittedOn,
    ROW_NUMBER() OVER (PARTITION BY SubmissionId ORDER BY MIN(CreatedOn) DESC, FileId DESC) AS NewestFirst
  FROM Ev
  WHERE Type = 'Submitted' AND FileId IS NOT NULL
  GROUP BY SubmissionId, FileId
),
Applications AS (
  SELECT SubmissionId, MAX(CreatedOn) AS LastAppliedOn
  FROM Ev
  WHERE Type = 'RegistrationApplicationSubmitted'
  GROUP BY SubmissionId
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
  SELECT f.SubmissionId, f.FileId, f.SubmittedOn, f.NewestFirst,
    d.Decision, d.CreatedOn AS DecidedOn, COALESCE(d.IsAccepted, 0) AS IsAccepted,
    -- The accepted file that counts is the one decided last, not the one submitted last.
    ROW_NUMBER() OVER (PARTITION BY f.SubmissionId, COALESCE(d.IsAccepted, 0)
      ORDER BY d.CreatedOn DESC, f.SubmittedOn DESC) AS LastDecidedFirst
  FROM Files f
    LEFT JOIN FileDecisions d ON d.SubmissionId = f.SubmissionId AND d.FileId = f.FileId AND d.NewestFirst = 1
),
FileStatuses AS (
  SELECT r.FileId, s.RegistrationYear, s.SenderId,
    CASE
      WHEN c.SubmissionId IS NOT NULL THEN 'Cancelled'
      WHEN r.IsAccepted = 1 AND r.LastDecidedFirst = 1 THEN 'Accepted'
      WHEN r.IsAccepted = 1 OR r.NewestFirst > 1 THEN 'Replaced'
      WHEN r.Decision IS NOT NULL AND (a.LastAppliedOn IS NULL OR a.LastAppliedOn <= r.DecidedOn) THEN r.Decision
      WHEN a.LastAppliedOn IS NULL OR a.LastAppliedOn < r.SubmittedOn THEN 'Not applied'
      ELSE 'Awaiting'
    END AS Status
  FROM RankedFiles r
    INNER JOIN Subs s ON s.SubmissionId = r.SubmissionId
    LEFT JOIN Applications a ON a.SubmissionId = r.SubmissionId
    LEFT JOIN Cancelled c ON c.SubmissionId = r.SubmissionId
),
FileNames AS (
  SELECT DISTINCT FileId, FileName
  FROM rpd.cosmos_file_metadata
  WHERE FileType = 'CompanyDetails'
),
FileRows AS (
  SELECT DISTINCT st.RegistrationYear, st.Status,
    CAST(d.organisation_id AS NVARCHAR(50)) AS ProducerReference,
    NULLIF(TRIM(d.subsidiary_id), '') AS SubsidiaryReference,
    UPPER(TRIM(d.organisation_size)) AS Size
  FROM FileStatuses st
    INNER JOIN FileNames n ON n.FileId = st.FileId
    INNER JOIN rpd.CompanyDetails d ON d.FileName = n.FileName
    LEFT JOIN rpd.Organisations sender ON sender.ExternalId = st.SenderId
  -- A direct producer reports for itself and its subsidiaries, with its own reference number in organisation_id.
  -- Rows with any other organisation_id are left out.
  WHERE sender.ExternalId IS NULL
    OR sender.IsComplianceScheme = 1
    OR sender.ReferenceNumber = CAST(d.organisation_id AS NVARCHAR(50))
),
-- Includes organisations that are now listed as someone's subsidiary, and parents with only subsidiaries listed.
Appearances AS (
  SELECT ProducerReference AS ReferenceNumber, Status
  FROM FileRows
  WHERE RegistrationYear = @Year
  UNION
  SELECT SubsidiaryReference, Status
  FROM FileRows
  WHERE RegistrationYear = @Year AND SubsidiaryReference IS NOT NULL
),
ThisYear AS (
  SELECT ReferenceNumber, Status,
    ROW_NUMBER() OVER (PARTITION BY ReferenceNumber ORDER BY
      CASE Status
        WHEN 'Accepted' THEN 1
        WHEN 'Awaiting' THEN 2
        WHEN 'Queried' THEN 3
        WHEN 'Not applied' THEN 4
        WHEN 'Rejected' THEN 6
        WHEN 'Cancelled' THEN 7
        WHEN 'Replaced' THEN 8
        ELSE 5
      END, Status) AS BestFirst
  FROM Appearances
),
Accepted AS (
  SELECT DISTINCT RegistrationYear, ProducerReference AS ReferenceNumber
  FROM FileRows
  WHERE Status = 'Accepted' AND SubsidiaryReference IS NULL AND Size = @Size
),
-- Leaves out anyone we no longer expect to register for themselves.
Expected AS (
  SELECT DISTINCT a.ReferenceNumber
  FROM Accepted a
    INNER JOIN rpd.Organisations o ON o.ReferenceNumber = a.ReferenceNumber
  WHERE a.RegistrationYear = @Year - 1
    AND o.IsDeleted = 0
    AND COALESCE(o.IsComplianceScheme, 0) = 0
    AND NOT EXISTS (
      SELECT 1
      FROM rpd.OrganisationRelationships r
      WHERE r.SecondOrganisationId = o.Id AND r.RelationToDate IS NULL
    )
)
SELECT CAST(0 AS BIT) AS RegisteredLastYear, 'Accepted' AS Status, COUNT(*) AS Producers
FROM Accepted
WHERE RegistrationYear = @Year
UNION ALL
SELECT CAST(1 AS BIT) AS RegisteredLastYear, COALESCE(t.Status, 'None') AS Status, COUNT(*) AS Producers
FROM Expected e
  LEFT JOIN ThisYear t ON t.ReferenceNumber = e.ReferenceNumber AND t.BestFirst = 1
GROUP BY COALESCE(t.Status, 'None')
