-- Files sent again after a submission was first accepted, by month, for submissions due by one deadline.
-- Doesn't use IsResubmission, because it is missing from many packaging files.
WITH Subs AS (
  SELECT SubmissionId,
    MAX(SubmissionType) AS SubmissionType,
    TRIM(MAX(SubmissionPeriod)) AS SubmissionPeriod,
    MAX(RegistrationJourney) AS Journey
  FROM rpd.Submissions
  WHERE SubmissionType IN ('Registration', 'Producer')
  GROUP BY SubmissionId
),
-- Each load reads some events again, so the same event can have several rows.
Ev AS (
  SELECT e.SubmissionEventId,
    MAX(e.SubmissionId) AS SubmissionId,
    MAX(s.SubmissionType) AS SubmissionType,
    MAX(e.Type) AS Type,
    MAX(NULLIF(TRIM(e.Decision), '')) AS Decision,
    MAX(NULLIF(TRIM(e.FileId), '')) AS FileId,
    MIN(CONVERT(DATETIME2, LEFT(e.Created, 23))) AS CreatedOn
  FROM rpd.SubmissionEvents e
    INNER JOIN Subs s ON s.SubmissionId = e.SubmissionId
  WHERE ((s.SubmissionType = 'Registration' AND RIGHT(s.SubmissionPeriod, 4) = CAST(@Year AS NVARCHAR(4)))
      OR (s.SubmissionType = 'Producer' AND RIGHT(s.SubmissionPeriod, 4) = CAST(@Year - 1 AS NVARCHAR(4))
        AND s.SubmissionPeriod LIKE CASE @Size WHEN 'L' THEN 'Jan%Jun%' ELSE 'Jul%Dec%' END))
    AND e.Type IN ('Submitted', 'RegistrationApplicationSubmitted', 'RegulatorRegistrationDecision', 'RegulatorPoMDecision')
  GROUP BY e.SubmissionEventId
),
-- Most registrations don't record a journey. Those with any large producers count towards the large deadline.
RegistrationSizes AS (
  SELECT e.SubmissionId, MIN(UPPER(TRIM(d.organisation_size))) AS Size
  FROM Ev e
    INNER JOIN rpd.cosmos_file_metadata cfm ON cfm.FileId = e.FileId AND cfm.FileType = 'CompanyDetails'
    INNER JOIN rpd.CompanyDetails d ON d.FileName = cfm.FileName
  WHERE e.SubmissionType = 'Registration' AND e.Type = 'Submitted'
    AND NULLIF(TRIM(d.subsidiary_id), '') IS NULL
  GROUP BY e.SubmissionId
),
DueSubmissions AS (
  SELECT s.SubmissionId, CASE WHEN s.SubmissionType = 'Registration' THEN 1 ELSE 0 END AS IsRegistration
  FROM Subs s
    LEFT JOIN RegistrationSizes z ON z.SubmissionId = s.SubmissionId
  WHERE s.SubmissionType = 'Producer'
    OR CASE WHEN s.Journey LIKE '%Large%' THEN 'L' WHEN s.Journey LIKE '%Small%' THEN 'S' ELSE z.Size END = @Size
),
FirstAcceptances AS (
  SELECT SubmissionId, MIN(CreatedOn) AS AcceptedOn
  FROM Ev
  WHERE Decision IN ('Accepted', 'Approved')
  GROUP BY SubmissionId
)
SELECT
  CAST(due.IsRegistration AS BIT) AS IsRegistration,
  YEAR(e.CreatedOn) AS Year,
  MONTH(e.CreatedOn) AS Month,
  COUNT(*) AS Files
FROM Ev e
  INNER JOIN DueSubmissions due ON due.SubmissionId = e.SubmissionId
  INNER JOIN FirstAcceptances a ON a.SubmissionId = e.SubmissionId
WHERE e.Type = 'Submitted' AND e.CreatedOn > a.AcceptedOn
GROUP BY due.IsRegistration, YEAR(e.CreatedOn), MONTH(e.CreatedOn)
