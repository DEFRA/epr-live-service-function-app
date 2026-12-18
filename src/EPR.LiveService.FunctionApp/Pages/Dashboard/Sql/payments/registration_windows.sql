-- Earlier years are left out because their submission data isn't reliable enough.
SELECT
  w.WindowType,
  w.RegistrationYear,
  w.OpeningDate,
  w.DeadlineDate,
  w.ClosingDate
FROM Lookup.SubmissionPeriod w
WHERE w.RegistrationYear >= 2026
