-- Producers of one size with an accepted registration for the year, but no accepted packaging data for one
-- period. Uses the same rules as packaging.sql, so it matches the counts on the page.
WITH Subs AS (
  SELECT SubmissionId,
    MAX(SubmissionType) AS SubmissionType,
    MAX(OrganisationId) AS SenderId,
    MAX(NULLIF(TRIM(ComplianceSchemeId), '')) AS SchemeId,
    TRY_CAST(RIGHT(TRIM(MAX(SubmissionPeriod)), 4) AS INT) AS PeriodYear
  FROM rpd.Submissions
  WHERE SubmissionType IN ('Registration', 'Producer')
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
  WHERE ((s.SubmissionType = 'Registration' AND s.PeriodYear = @Year)
      OR (s.SubmissionType = 'Producer' AND s.PeriodYear = @Year - 1))
    AND e.Type IN ('Submitted', 'RegulatorRegistrationDecision', 'RegulatorPoMDecision')
  GROUP BY e.SubmissionEventId
),
Files AS (
  SELECT SubmissionId, FileId, MIN(CreatedOn) AS SubmittedOn,
    ROW_NUMBER() OVER (PARTITION BY SubmissionId ORDER BY MIN(CreatedOn) DESC, FileId DESC) AS NewestFirst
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
  WHERE e.Type <> 'Submitted'
),
FileDecisions AS (
  SELECT SubmissionId, FileId, Decision, CreatedOn,
    CASE WHEN Decision IN ('Accepted', 'Approved') THEN 1 ELSE 0 END AS IsAccepted,
    ROW_NUMBER() OVER (PARTITION BY SubmissionId, FileId ORDER BY CreatedOn DESC, SubmissionEventId DESC) AS NewestFirst
  FROM MatchedDecisions
  WHERE MatchNumber = 1
),
RankedFiles AS (
  SELECT f.SubmissionId, f.FileId, f.NewestFirst, d.Decision, COALESCE(d.IsAccepted, 0) AS IsAccepted,
    -- The accepted file that counts is the one decided last, not the one submitted last.
    ROW_NUMBER() OVER (PARTITION BY f.SubmissionId, COALESCE(d.IsAccepted, 0)
      ORDER BY d.CreatedOn DESC, f.SubmittedOn DESC) AS LastDecidedFirst
  FROM Files f
    LEFT JOIN FileDecisions d ON d.SubmissionId = f.SubmissionId AND d.FileId = f.FileId AND d.NewestFirst = 1
),
FileStatuses AS (
  SELECT r.FileId, s.SubmissionType, s.SenderId, s.SchemeId,
    CASE
      WHEN c.SubmissionId IS NOT NULL THEN 'Cancelled'
      WHEN r.IsAccepted = 1 AND r.LastDecidedFirst = 1 THEN 'Accepted'
      WHEN r.IsAccepted = 1 OR r.NewestFirst > 1 THEN 'Replaced'
      ELSE COALESCE(r.Decision, 'Awaiting')
    END AS Status
  FROM RankedFiles r
    INNER JOIN Subs s ON s.SubmissionId = r.SubmissionId
    LEFT JOIN Cancelled c ON c.SubmissionId = r.SubmissionId
),
FileNames AS (
  SELECT DISTINCT FileId, FileName
  FROM rpd.cosmos_file_metadata
  WHERE FileType IN ('CompanyDetails', 'Pom')
),
SentFiles AS (
  SELECT n.FileName, st.SubmissionType, st.Status,
    COALESCE(cs.Name, sender.Name, 'Sender not found') AS SentBy,
    -- Empty if the sender can report for anyone, or we don't know who it is.
    CASE WHEN sender.IsComplianceScheme = 1 THEN NULL ELSE sender.ReferenceNumber END AS OnlyProducer
  FROM FileStatuses st
    INNER JOIN FileNames n ON n.FileId = st.FileId
    LEFT JOIN rpd.Organisations sender ON sender.ExternalId = st.SenderId
    LEFT JOIN rpd.ComplianceSchemes cs ON cs.ExternalId = st.SchemeId
),
Registered AS (
  SELECT DISTINCT CAST(d.organisation_id AS NVARCHAR(50)) AS ReferenceNumber, f.SentBy
  FROM SentFiles f
    INNER JOIN rpd.CompanyDetails d ON d.FileName = f.FileName
  WHERE f.SubmissionType = 'Registration'
    AND f.Status = 'Accepted'
    AND NULLIF(TRIM(d.subsidiary_id), '') IS NULL
    AND UPPER(TRIM(d.organisation_size)) = @Size
    -- A direct producer reports for itself and its subsidiaries, with its own reference number in organisation_id.
    -- Rows with any other organisation_id are left out.
    AND (f.OnlyProducer IS NULL OR f.OnlyProducer = CAST(d.organisation_id AS NVARCHAR(50)))
),
PackagingRows AS (
  SELECT DISTINCT f.Status,
    CAST(p.organisation_id AS NVARCHAR(50)) AS ProducerReference,
    NULLIF(TRIM(p.subsidiary_id), '') AS SubsidiaryReference
  FROM SentFiles f
    INNER JOIN rpd.Pom p ON p.FileName = f.FileName
  WHERE f.SubmissionType = 'Producer'
    AND p.submission_period = @PackagingPeriod
    AND (f.OnlyProducer IS NULL OR f.OnlyProducer = CAST(p.organisation_id AS NVARCHAR(50)))
),
Appearances AS (
  SELECT ProducerReference AS ReferenceNumber, Status
  FROM PackagingRows
  UNION
  SELECT SubsidiaryReference, Status
  FROM PackagingRows
  WHERE SubsidiaryReference IS NOT NULL
),
Packaging AS (
  SELECT ReferenceNumber, Status,
    ROW_NUMBER() OVER (PARTITION BY ReferenceNumber ORDER BY
      CASE Status
        WHEN 'Accepted' THEN 1
        WHEN 'Awaiting' THEN 2
        WHEN 'Queried' THEN 3
        WHEN 'Rejected' THEN 5
        WHEN 'Cancelled' THEN 6
        WHEN 'Replaced' THEN 7
        ELSE 4
      END, Status) AS BestFirst
  FROM Appearances
),
Senders AS (
  SELECT ReferenceNumber, STRING_AGG(SentBy, '; ') WITHIN GROUP (ORDER BY SentBy) AS RegistrationSentBy
  FROM Registered
  GROUP BY ReferenceNumber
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
)
SELECT DISTINCT
  COALESCE(p.Status, 'None') AS GroupName,
  r.ReferenceNumber,
  o.Name,
  m.CurrentScheme,
  r.RegistrationSentBy
FROM Senders r
  LEFT JOIN Packaging p ON p.ReferenceNumber = r.ReferenceNumber AND p.BestFirst = 1
  LEFT JOIN rpd.Organisations o ON o.ReferenceNumber = r.ReferenceNumber
  LEFT JOIN CurrentSchemes m ON m.OrganisationId = o.Id
WHERE COALESCE(p.Status, 'None') <> 'Accepted'
  AND (
    @Scheme IS NULL
    OR m.IsInChosenScheme = 1
    OR (@Scheme = 'any' AND m.OrganisationId IS NOT NULL)
    OR (@Scheme = 'none' AND m.OrganisationId IS NULL)
  )
  AND (
    @Term IS NULL
    OR r.ReferenceNumber = @Term
    OR CHARINDEX(@Term, o.Name) > 0
  )
ORDER BY o.Name, r.ReferenceNumber
