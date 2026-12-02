namespace Vakantiepark.Application.Helpers
{
    // US-58: how the pool is open on one date, after the exception, weekday and standard rules are combined.
    public class PoolDay
    {
        public bool IsClosed { get; set; }
        public TimeOnly OpensAt { get; set; }
        public TimeOnly ClosesAt { get; set; }
        public int Capacity { get; set; }

        // The beheerder's reason for an exception, e.g. "Tweede Kerstdag"; empty for a usual day.
        public string? Reason { get; set; }
    }
}
