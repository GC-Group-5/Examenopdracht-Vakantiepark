namespace Vakantiepark.Shared.DTOs.Swimming
{
    public class PoolExceptionResponse
    {
        public Guid Id { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public bool IsClosed { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
        public int? Capacity { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}
