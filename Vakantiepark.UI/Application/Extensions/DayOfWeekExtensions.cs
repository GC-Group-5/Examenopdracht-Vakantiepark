namespace Vakantiepark.UI.Application.Extensions
{
    public static class DayOfWeekExtensions
    {
        // The app runs in the Dutch culture, so the weekday name comes out in Dutch.
        public static string DayName(this DayOfWeek day)
            => DateTime.Today.AddDays(day - DateTime.Today.DayOfWeek).ToString("dddd");
    }
}
