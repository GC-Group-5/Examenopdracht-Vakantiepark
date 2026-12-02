namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-23: the slots of one day, and how many places the guest may still reserve that day.
    public class SwimDayResponse
    {
        public DateOnly Date { get; set; }
        public List<SwimSlotResponse> Slots { get; set; } = [];
        public int PlacesLeftForBooking { get; set; }
    }
}
