namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: all seven weekdays are saved together, like the form on the settings page.
    public class SavePoolWeekdaysRequest
    {
        public List<SavePoolWeekdayRequest> Weekdays { get; set; } = [];

        // Sent again as true after the beheerder has seen which reservations are cancelled.
        public bool ConfirmAffectedReservations { get; set; }
    }
}
