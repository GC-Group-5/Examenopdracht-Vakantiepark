namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: a day of the stay the guest can pick; a closed day is listed so the app can show it as closed.
    public class SwimDayOptionResponse
    {
        public DateOnly Date { get; set; }
        public bool IsClosed { get; set; }
    }
}
