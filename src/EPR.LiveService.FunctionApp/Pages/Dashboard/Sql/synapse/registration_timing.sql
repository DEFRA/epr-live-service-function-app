-- When each producer of one size was first in a submitted registration file, accepted or not.
WITH Subs AS (
  SELECT SubmissionId,
    MAX(OrganisationId) AS SenderId,
    TRY_CAST(RIGHT(TRIM(MAX(SubmissionPeriod)), 4) AS INT) AS PeriodYear
  FROM rpd.Submissions
  WHERE SubmissionType = 'Registration'
  GROUP BY SubmissionId
),
-- Each load reads some events again, so the same event can have several rows.
SubmittedFiles AS (
  SELECT SubmissionId, FileId, MIN(CONVERT(DATETIME2, LEFT(Created, 23))) AS SubmittedOn
  FROM rpd.SubmissionEvents
  WHERE Type = 'Submitted' AND NULLIF(TRIM(FileId), '') IS NOT NULL
  GROUP BY SubmissionId, FileId
),
Files AS (
  SELECT f.FileId, s.SenderId, f.SubmittedOn,
    MIN(f.SubmittedOn) OVER (PARTITION BY f.SubmissionId) AS SubmissionStartedOn
  FROM SubmittedFiles f
    INNER JOIN Subs s ON s.SubmissionId = f.SubmissionId
  WHERE s.PeriodYear = @Year
),
FileNames AS (
  SELECT DISTINCT FileId, FileName
  FROM rpd.cosmos_file_metadata
  WHERE FileType = 'CompanyDetails'
),
Appearances AS (
  SELECT d.organisation_id AS Producer,
    f.SubmittedOn AS FirstAppearedOn,
    f.SubmissionStartedOn,
    ROW_NUMBER() OVER (PARTITION BY d.organisation_id ORDER BY f.SubmittedOn, f.SubmissionStartedOn) AS OldestFirst
  FROM Files f
    INNER JOIN FileNames n ON n.FileId = f.FileId
    INNER JOIN rpd.CompanyDetails d ON d.FileName = n.FileName
    LEFT JOIN rpd.Organisations sender ON sender.ExternalId = f.SenderId
  WHERE NULLIF(TRIM(d.subsidiary_id), '') IS NULL
    AND UPPER(TRIM(d.organisation_size)) = @Size
    -- A direct producer reports for itself and its subsidiaries, with its own reference number in organisation_id.
    -- Rows with any other organisation_id are left out.
    AND (sender.ExternalId IS NULL
      OR sender.IsComplianceScheme = 1
      OR sender.ReferenceNumber = CAST(d.organisation_id AS NVARCHAR(50)))
  GROUP BY d.organisation_id, f.SubmittedOn, f.SubmissionStartedOn
)
SELECT
  COUNT(CASE WHEN FirstAppearedOn < DATEADD(DAY, -7, @DayAfterDeadline) THEN 1 END) AS BeforeFinalWeek,
  COUNT(CASE WHEN FirstAppearedOn >= DATEADD(DAY, -7, @DayAfterDeadline) AND FirstAppearedOn < @DayAfterDeadline THEN 1 END) AS InFinalWeek,
  COUNT(CASE WHEN FirstAppearedOn >= @DayAfterDeadline AND SubmissionStartedOn < @DayAfterDeadline THEN 1 END) AS AddedAfterDeadline,
  COUNT(CASE WHEN SubmissionStartedOn >= @DayAfterDeadline THEN 1 END) AS FromALateSubmission
FROM Appearances
WHERE OldestFirst = 1
