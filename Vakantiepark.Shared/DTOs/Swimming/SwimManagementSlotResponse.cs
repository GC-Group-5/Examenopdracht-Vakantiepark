namespace Vakantiepark.Shared.DTOs.Swimming
{
    public class SwimManagementSlotResponse
    {
        public Guid Id { get; set; }
        public DateOnly Date { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int Capacity { get; set; }
        public int OccupiedPeople { get; set; }
        public int GuestsOverCapacity { get; set; }
        public string CapacityChangeReason { get; set; } = string.Empty;
        public List<SwimReservationResponse> Reservations { get; set; } = [];
    }

    public class SwimReservationResponse
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public string GuestName { get; set; } = string.Empty;
        public string BookingNumber { get; set; } = string.Empty;
        public int NumberOfPeople { get; set; }
    }
}
