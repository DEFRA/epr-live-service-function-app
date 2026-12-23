-- Every submitted file that includes one organisation, and who sent it.
-- A file has several rows if the organisation appears in it in more than one way.
WITH Files AS (
  SELECT DISTINCT
    d.FileName,
    1 AS IsRegistration,
    d.organisation_id AS ReportedUnder,
    CASE WHEN NULLIF(TRIM(d.subsidiary_id), '') IS NULL THEN 1 ELSE 0 END AS IsOwnRow,
    CASE WHEN d.subsidiary_id = @Reference THEN 1 ELSE 0 END AS IsSubsidiaryRow,
    -- Leave out the codes of the organisation's own subsidiaries. leaver_code holds joiner codes too.
    CASE WHEN NULLIF(TRIM(d.subsidiary_id), '') IS NULL OR d.subsidiary_id = @Reference
      THEN NULLIF(TRIM(d.leaver_code), '') END AS Code,
    CASE WHEN NULLIF(TRIM(d.subsidiary_id), '') IS NULL OR d.subsidiary_id = @Reference
      THEN NULLIF(TRIM(d.joiner_date), '') END AS JoinerDate,
    CASE WHEN NULLIF(TRIM(d.subsidiary_id), '') IS NULL OR d.subsidiary_id = @Reference
      THEN NULLIF(TRIM(d.leaver_date), '') END AS LeaverDate
  FROM rpd.CompanyDetails d
  WHERE d.organisation_id = TRY_CAST(@Reference AS INT) OR d.subsidiary_id = @Reference
  UNION ALL
  SELECT DISTINCT
    p.FileName,
    0,
    p.organisation_id,
    CASE WHEN NULLIF(TRIM(p.subsidiary_id), '') IS NULL THEN 1 ELSE 0 END,
    CASE WHEN p.subsidiary_id = @Reference THEN 1 ELSE 0 END,
    NULL,
    NULL,
    NULL
  FROM rpd.Pom p
  WHERE p.organisation_id = TRY_CAST(@Reference AS INT) OR p.subsidiary_id = @Reference
)
-- DISTINCT because rpd.cosmos_file_metadata can hold the same file more than once.
SELECT DISTINCT
  Files.FileName,
  CAST(Files.IsRegistration AS BIT) AS IsRegistration,
  CAST(Files.ReportedUnder AS NVARCHAR(10)) AS ReportedUnder,
  CAST(Files.IsOwnRow AS BIT) AS IsOwnRow,
  CAST(Files.IsSubsidiaryRow AS BIT) AS IsSubsidiaryRow,
  Files.Code,
  code.Description AS CodeMeaning,
  Files.JoinerDate,
  Files.LeaverDate,
  cfm.FileId,
  cfm.BlobName,
  cfm.SubmissionId,
  COALESCE(s.SubmissionPeriod, cfm.SubmissionPeriod) AS SubmissionPeriod,
  COALESCE(s.OrganisationId, cfm.OrganisationId) AS SenderExternalId,
  sender.ReferenceNumber AS SenderReferenceNumber,
  sender.Name AS SenderName,
  sender.IsComplianceScheme AS SenderIsOperator,
  COALESCE(s.ComplianceSchemeId, cfm.ComplianceSchemeId) AS SchemeExternalId,
  cs.Name AS SchemeName
FROM Files
  LEFT JOIN rpd.cosmos_file_metadata cfm ON cfm.FileName = Files.FileName
  LEFT JOIN rpd.Submissions s ON s.SubmissionId = cfm.SubmissionId
  LEFT JOIN rpd.Organisations sender ON sender.ExternalId = COALESCE(s.OrganisationId, cfm.OrganisationId)
  LEFT JOIN rpd.ComplianceSchemes cs ON cs.ExternalId = COALESCE(s.ComplianceSchemeId, cfm.ComplianceSchemeId)
  LEFT JOIN rpd.CodeStatusConfigs code ON code.Code = Files.Code
