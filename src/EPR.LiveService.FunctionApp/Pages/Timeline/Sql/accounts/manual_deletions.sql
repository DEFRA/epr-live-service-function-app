-- The table is created by the manual account deletion script, so it may not exist in
-- every environment. OBJECT_ID is also null if we don't have permission to see it.
IF OBJECT_ID(N'dbo.OfflineSpExecutionLog') IS NULL
  SELECT
    CAST(0 AS BIT) AS LogIsAvailable,
    CAST(NULL AS DATETIMEOFFSET) AS RunDate,
    CAST(NULL AS NVARCHAR(250)) AS SpName,
    CAST(NULL AS NVARCHAR(250)) AS SystemUser,
    CAST(NULL AS NVARCHAR(250)) AS Arguments;
ELSE
  SELECT
    CAST(1 AS BIT) AS LogIsAvailable,
    l.RunDate,
    l.SpName,
    l.SystemUser,
    l.Arguments_CSV AS Arguments
  FROM dbo.OfflineSpExecutionLog l
  WHERE l.Arguments_CSV LIKE '@Organisation[_]RefNo = ' + @Reference + ';%'
    OR l.Arguments_CSV LIKE '%;OrgRef=' + @Reference + ';%'
  ORDER BY l.RunDate DESC;
