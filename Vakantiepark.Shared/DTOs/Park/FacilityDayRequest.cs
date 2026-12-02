namespace Vakantiepark.Shared.DTOs.Park
{
    // US-28: one weekday of the opening times staff sets; both times empty means closed.
    public class FacilityDayRequest
    {
        public DayOfWeek Day { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
    }
}
