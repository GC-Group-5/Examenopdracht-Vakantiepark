namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-24: one of the guest's own swim reservations, with whether he may still cancel it.
    public class MySwimReservationResponse
    {
        public Guid Id { get; set; }
        public Guid SwimSlotId { get; set; }
        public DateOnly Date { get; set; }
        public TimeOnly StartTime { get; set; }
        public TimeOnly EndTime { get; set; }
        public int NumberOfPeople { get; set; }
        public bool CanCancel { get; set; }
    }
}
