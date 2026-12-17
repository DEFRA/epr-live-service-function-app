-- The latest files submitted, applications submitted and regulator decisions, for any period.
WITH Latest AS (
  -- Each load reads some events again, so the same event can have several rows.
  SELECT TOP (50) SubmissionEventId,
    MAX(SubmissionId) AS SubmissionId,
    MAX(Type) AS Type,
    MAX(NULLIF(TRIM(Decision), '')) AS Decision,
    MAX(NULLIF(TRIM(FileId), '')) AS FileId,
    MAX(Created) AS Created
  FROM rpd.SubmissionEvents
  WHERE Type IN (
    'Submitted',
    'RegistrationApplicationSubmitted',
    'PackagingResubmissionApplicationSubmitted',
    'RegulatorRegistrationDecision',
    'RegulatorPoMDecision'
  )
  GROUP BY SubmissionEventId
  ORDER BY MAX(Created) DESC, SubmissionEventId DESC
),
Subs AS (
  SELECT s.SubmissionId,
    MAX(s.SubmissionType) AS SubmissionType,
    MAX(s.OrganisationId) AS SenderId,
    MAX(NULLIF(TRIM(s.ComplianceSchemeId), '')) AS SchemeId,
    MAX(s.SubmissionPeriod) AS SubmissionPeriod
  FROM rpd.Submissions s
    INNER JOIN Latest l ON l.SubmissionId = s.SubmissionId
  GROUP BY s.SubmissionId
)
SELECT
  CONVERT(DATETIMEOFFSET, l.Created) AS CreatedOn,
  l.Type,
  l.Decision,
  CAST(CASE WHEN l.FileId IS NULL THEN 0 ELSE 1 END AS BIT) AS HasFileId,
  s.SubmissionType,
  s.SubmissionPeriod,
  sender.ReferenceNumber AS SenderReferenceNumber,
  sender.Name AS SenderName,
  cs.Name AS SchemeName
FROM Latest l
  LEFT JOIN Subs s ON s.SubmissionId = l.SubmissionId
  LEFT JOIN rpd.Organisations sender ON sender.ExternalId = s.SenderId
  LEFT JOIN rpd.ComplianceSchemes cs ON cs.ExternalId = s.SchemeId
ORDER BY l.Created DESC, l.SubmissionEventId DESC
