using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: other times or capacity for a period or one date, or closed. Empty fields keep the usual value.
    public class SavePoolExceptionRequest
    {
        [Required(ErrorMessage = "Vul de begindatum in.")]
        public DateOnly? StartDate { get; set; }

        [Required(ErrorMessage = "Vul de einddatum in.")]
        public DateOnly? EndDate { get; set; }

        public bool IsClosed { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }

        [Range(0, 1000, ErrorMessage = "De capaciteit per zwemblok moet tussen 0 en 1000 personen liggen.")]
        public int? Capacity { get; set; }

        [Required(ErrorMessage = "Vul een korte reden in, bijvoorbeeld 'Tweede Kerstdag'.")]
        [StringLength(200, ErrorMessage = "De reden mag maximaal 200 tekens zijn.")]
        public string Reason { get; set; } = string.Empty;

        // Sent again as true after the beheerder has seen which reservations are cancelled.
        public bool ConfirmAffectedReservations { get; set; }
    }
}
