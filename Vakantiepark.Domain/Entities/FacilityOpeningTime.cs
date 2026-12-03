namespace Vakantiepark.Domain.Entities
{
    // US-28: one weekday's opening times of a facility. Both times empty means the facility is closed that day.
    public class FacilityOpeningTime
    {
        public Guid Id { get; set; }

        // Park time (Europe/Amsterdam). ClosesAt may be earlier than OpensAt when the time runs past midnight.
        public DayOfWeek Day { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }

        // Navigation Keys
        public Guid FacilityId { get; set; }

        // Navigation Properties
        public ParkFacility Facility { get; set; } = null!;
    }
}
