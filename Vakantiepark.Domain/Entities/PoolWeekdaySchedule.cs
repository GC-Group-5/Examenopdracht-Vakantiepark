using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // US-58: other pool times or capacity on one weekday, or closed; empty fields use the default in ParkSettings.
    public class PoolWeekdaySchedule : IEntity
    {
        public Guid Id { get; set; }
        public DayOfWeek Day { get; set; }
        public bool IsClosed { get; set; }

        // Park time (Europe/Amsterdam).
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
        public int? Capacity { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}