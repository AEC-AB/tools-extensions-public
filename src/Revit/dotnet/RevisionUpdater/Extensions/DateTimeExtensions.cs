using System.Globalization;

namespace RevisionUpdater.Extensions;

public static class DateTimeExtensions
{
    public static int ToWeekOfYear(this DateTime date)
    {
        int weekOfYear = CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(date, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
        return weekOfYear;
    }
}
