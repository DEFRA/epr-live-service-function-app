-- Submissions due by one deadline, by current status and when they were first accepted.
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
Summaries AS (
  SELECT SubmissionId,
    MAX(CASE WHEN Type = 'RegistrationApplicationSubmitted' THEN CreatedOn END) AS LastAppliedOn,
    MAX(CASE WHEN Type = 'Submitted' THEN CreatedOn END) AS LastFileOn,
    MIN(CASE WHEN Decision IN ('Accepted', 'Approved') THEN CreatedOn END) AS FirstAcceptedOn,
    MAX(CASE WHEN Decision = 'Cancelled' THEN 1 ELSE 0 END) AS IsCancelled
  FROM Ev
  GROUP BY SubmissionId
),
Decisions AS (
  SELECT SubmissionId, COALESCE(Decision, 'No decision given') AS Decision, CreatedOn,
    ROW_NUMBER() OVER (PARTITION BY SubmissionId ORDER BY CreatedOn DESC, SubmissionEventId DESC) AS NewestFirst
  FROM Ev
  WHERE Type IN ('RegulatorRegistrationDecision', 'RegulatorPoMDecision')
),
Statuses AS (
  SELECT due.IsRegistration,
    CASE
      WHEN m.IsCancelled = 1 THEN 'Cancelled'
      WHEN due.IsRegistration = 1 AND m.LastAppliedOn IS NULL AND d.Decision IS NULL THEN 'Not applied'
      WHEN d.Decision IS NULL THEN 'Awaiting'
      WHEN CASE WHEN due.IsRegistration = 1 THEN m.LastAppliedOn ELSE m.LastFileOn END > d.CreatedOn THEN 'Awaiting'
      ELSE d.Decision
    END AS Status,
    CASE
      WHEN m.FirstAcceptedOn IS NULL THEN 'Never'
      WHEN m.FirstAcceptedOn < @DayAfterDeadline THEN 'Deadline'
      WHEN m.FirstAcceptedOn < DATEADD(DAY, 30, @DayAfterDeadline) THEN '30'
      WHEN m.FirstAcceptedOn < DATEADD(DAY, 60, @DayAfterDeadline) THEN '60'
      WHEN m.FirstAcceptedOn < DATEADD(DAY, 90, @DayAfterDeadline) THEN '90'
      ELSE 'Later'
    END AS FirstAccepted
  FROM DueSubmissions due
    INNER JOIN Summaries m ON m.SubmissionId = due.SubmissionId
    LEFT JOIN Decisions d ON d.SubmissionId = due.SubmissionId AND d.NewestFirst = 1
  WHERE m.LastFileOn IS NOT NULL
)
SELECT CAST(IsRegistration AS BIT) AS IsRegistration, Status, FirstAccepted, COUNT(*) AS Submissions
FROM Statuses
GROUP BY IsRegistration, Status, FirstAccepted
