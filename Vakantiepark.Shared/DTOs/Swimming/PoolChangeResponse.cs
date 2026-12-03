namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: a change that closes or shortens days with reservations is only saved after confirmation.
    public class PoolChangeResponse
    {
        public bool Saved { get; set; }
        public bool RequiresConfirmation { get; set; }
        public string? Message { get; set; }
        public List<AffectedSwimReservationResponse> AffectedReservations { get; set; } = [];
        public int CancelledReservations { get; set; }
    }

    public class AffectedSwimReservationResponse
    {
        public DateOnly Date { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public string BookingNumber { get; set; } = string.Empty;
        public string GuestName { get; set; } = string.Empty;
        public int NumberOfPeople { get; set; }
    }
}
