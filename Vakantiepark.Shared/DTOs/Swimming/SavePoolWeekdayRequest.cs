using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: one weekday. Not closed and every field empty means the standard applies on that day.
    public class SavePoolWeekdayRequest
    {
        public DayOfWeek Day { get; set; }
        public bool IsClosed { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }

        [Range(0, 1000, ErrorMessage = "De capaciteit per zwemblok moet tussen 0 en 1000 personen liggen.")]
        public int? Capacity { get; set; }
    }
}
