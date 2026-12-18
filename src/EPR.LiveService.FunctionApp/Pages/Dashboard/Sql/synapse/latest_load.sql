-- When Synapse last loaded, and the last file it knows was submitted.
SELECT
  CONVERT(DATETIMEOFFSET, ev.LoadedOn) AS EventsLoadedOn,
  CONVERT(DATETIMEOFFSET, cd.LoadedOn) AS RegistrationFilesLoadedOn,
  CONVERT(DATETIMEOFFSET, pom.LoadedOn) AS PackagingFilesLoadedOn,
  CONVERT(DATETIMEOFFSET, batch.FinishedOn) AS EventLoadFinishedOn,
  CONVERT(DATETIMEOFFSET, ev.LastSubmitted) AS LastFileSubmittedOn
FROM (
    SELECT MAX(load_ts) AS LoadedOn,
      MAX(CASE WHEN Type = 'Submitted' THEN CONVERT(DATETIME2, LEFT(Created, 19)) END) AS LastSubmitted
    FROM rpd.SubmissionEvents
  ) ev
  CROSS JOIN (SELECT MAX(load_ts) AS LoadedOn FROM rpd.CompanyDetails) cd
  CROSS JOIN (SELECT MAX(load_ts) AS LoadedOn FROM rpd.Pom) pom
  CROSS JOIN (
    -- Written on every load, even when there are no new events.
    SELECT MAX(end_time_stamp) AS FinishedOn
    FROM dbo.batch_log
    WHERE ProcessName = 'sp_delete_duplicate_rows'
      AND SubProcessName = 'rpd.submissionEvents-distinct-SubmissionEventId'
  ) batch
