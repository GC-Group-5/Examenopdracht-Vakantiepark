using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // US-58: other pool times or capacity for a period or one date (StartDate == EndDate), or closed.
    // Wins over the weekday rule; empty fields fall back to the weekday rule and then to ParkSettings.
    public class PoolScheduleException : IEntity
    {
        public Guid Id { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public bool IsClosed { get; set; }

        // Park time (Europe/Amsterdam).
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
        public int? Capacity { get; set; }

        // Shown to staff and to guests on a closed day, e.g. "Tweede Kerstdag" or "Onderhoud".
        public string Reason { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
