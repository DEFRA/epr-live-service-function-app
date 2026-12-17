-- Organisations in no registration file submitted for this year or last year, and whether they have
-- ever been in a submitted file. Leaves out anyone who wouldn't register for themselves.
WITH Subs AS (
  SELECT SubmissionId,
    MAX(SubmissionType) AS SubmissionType,
    MAX(OrganisationId) AS SenderId,
    TRY_CAST(RIGHT(TRIM(MAX(SubmissionPeriod)), 4) AS INT) AS PeriodYear
  FROM rpd.Submissions
  WHERE SubmissionType IN ('Registration', 'Producer')
  GROUP BY SubmissionId
),
SentFiles AS (
  SELECT DISTINCT n.FileName, s.SubmissionType,
    CASE WHEN s.SubmissionType = 'Registration' AND s.PeriodYear IN (@Year, @Year - 1) THEN 1 ELSE 0 END AS IsRecentRegistration,
    -- Empty if the sender can report for anyone, or we don't know who it is.
    CASE WHEN sender.IsComplianceScheme = 1 THEN NULL ELSE sender.ReferenceNumber END AS OnlyProducer
  FROM rpd.SubmissionEvents e
    INNER JOIN Subs s ON s.SubmissionId = e.SubmissionId
    INNER JOIN rpd.cosmos_file_metadata n ON n.FileId = e.FileId
    LEFT JOIN rpd.Organisations sender ON sender.ExternalId = s.SenderId
  WHERE e.Type = 'Submitted' AND n.FileType IN ('CompanyDetails', 'Pom')
),
FileRows AS (
  SELECT DISTINCT f.IsRecentRegistration, f.OnlyProducer,
    CAST(d.organisation_id AS NVARCHAR(50)) AS ProducerReference,
    NULLIF(TRIM(d.subsidiary_id), '') AS SubsidiaryReference
  FROM SentFiles f
    INNER JOIN rpd.CompanyDetails d ON d.FileName = f.FileName
  WHERE f.SubmissionType = 'Registration'
  UNION
  SELECT DISTINCT f.IsRecentRegistration, f.OnlyProducer,
    CAST(p.organisation_id AS NVARCHAR(50)),
    NULLIF(TRIM(p.subsidiary_id), '')
  FROM SentFiles f
    INNER JOIN rpd.Pom p ON p.FileName = f.FileName
  WHERE f.SubmissionType = 'Producer'
),
-- A direct producer reports for itself and its subsidiaries, with its own reference number in organisation_id.
-- Rows with any other organisation_id are left out.
ValidRows AS (
  SELECT IsRecentRegistration, ProducerReference, SubsidiaryReference
  FROM FileRows
  WHERE OnlyProducer IS NULL OR OnlyProducer = ProducerReference
),
Appearances AS (
  SELECT ReferenceNumber, MAX(IsRecentRegistration) AS IsInARecentRegistration
  FROM (
    SELECT ProducerReference AS ReferenceNumber, IsRecentRegistration
    FROM ValidRows
    UNION ALL
    SELECT SubsidiaryReference, IsRecentRegistration
    FROM ValidRows
    WHERE SubsidiaryReference IS NOT NULL
  ) found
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
  CASE
    WHEN m.OrganisationId IS NOT NULL AND a.ReferenceNumber IS NOT NULL THEN 'Member in an earlier file'
    WHEN m.OrganisationId IS NOT NULL THEN 'Member never in a file'
    WHEN a.ReferenceNumber IS NOT NULL THEN 'No scheme and in an earlier file'
    ELSE 'No scheme and never in a file'
  END AS GroupName,
  o.ReferenceNumber,
  o.Name,
  m.CurrentScheme
FROM rpd.Organisations o
  LEFT JOIN Appearances a ON a.ReferenceNumber = o.ReferenceNumber
  LEFT JOIN CurrentSchemes m ON m.OrganisationId = o.Id
WHERE COALESCE(a.IsInARecentRegistration, 0) = 0
  AND o.IsDeleted = 0
  AND COALESCE(o.IsComplianceScheme, 0) = 0
  -- The system organisation (0) and regulators (6).
  AND COALESCE(o.OrganisationTypeId, -1) NOT IN (0, 6)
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
    OR o.ReferenceNumber = @Term
    OR CHARINDEX(@Term, o.Name) > 0
  )
ORDER BY o.Name, o.ReferenceNumber
