using System.Globalization;

namespace EPR.LiveService.FunctionApp.Pages;

public static class PageDates
{
    public static string Format(DateTime date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// The date in UTC, like every other date on the pages.
    /// </summary>
    public static string Format(DateTimeOffset date) => Format(date.UtcDateTime);

    public static string FormatWithTime(DateTimeOffset date) =>
        date.UtcDateTime.ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture);
}
