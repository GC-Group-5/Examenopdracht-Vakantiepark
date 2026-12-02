namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-25: one slot in the staff overview: occupancy, who is coming and why the capacity changed.
    public class SwimManagementSlotResponse
    {
        public Guid Id { get; set; }
        public DateOnly Date { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int Capacity { get; set; }
        public int ReservedPlaces { get; set; }

        // More reserved than the capacity, after a beheerder lowered it; the guests keep their places.
        public int PlacesOverCapacity { get; set; }

        public string CapacityChangeReason { get; set; } = string.Empty;

        // Started slots are history: the capacity can no longer change.
        public bool HasStarted { get; set; }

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
