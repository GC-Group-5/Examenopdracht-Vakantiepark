namespace Vakantiepark.Shared.DTOs.Park
{
    // US-28: one weekday of a facility's opening times; empty times mean closed.
    public class FacilityDayResponse
    {
        // System.DayOfWeek (Sunday is 0); the app shows the Dutch name.
        public DayOfWeek Day { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
    }
}
