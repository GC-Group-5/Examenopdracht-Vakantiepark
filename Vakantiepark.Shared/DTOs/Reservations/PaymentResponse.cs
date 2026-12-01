namespace Vakantiepark.Shared.DTOs.Reservations
{
    // US-47: one received payment on the reservation detail page.
    public class PaymentResponse
    {
        public decimal Amount { get; set; }
        public string Kind { get; set; } = string.Empty;
        public DateOnly PaidOn { get; set; }
        public string? Note { get; set; }
        public string RecordedBy { get; set; } = string.Empty;
        public DateTime RecordedAt { get; set; }
    }
}
