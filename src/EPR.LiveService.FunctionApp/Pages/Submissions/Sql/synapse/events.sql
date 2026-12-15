-- Files submitted and decisions made for whole submissions, including files that leave the organisation out.
SELECT DISTINCT
  e.SubmissionEventId,
  e.SubmissionId,
  e.Type,
  e.FileId,
  e.Decision,
  e.Comments,
  CONVERT(DATETIMEOFFSET, e.Created) AS CreatedOn
FROM rpd.SubmissionEvents e
WHERE e.SubmissionId IN @SubmissionIds -- expanded to a parameter list by Dapper
  AND e.Type IN (
    'Submitted',
    'RegistrationApplicationSubmitted',
    'PackagingResubmissionApplicationSubmitted',
    'RegulatorRegistrationDecision',
    'RegulatorPoMDecision'
  )
