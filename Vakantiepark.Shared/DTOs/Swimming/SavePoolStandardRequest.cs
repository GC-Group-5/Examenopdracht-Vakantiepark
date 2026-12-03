using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: the pool's usual day. Nullable so an empty field gets a Dutch "required" message instead of 0.
    public class SavePoolStandardRequest
    {
        [Required(ErrorMessage = "Vul de openingstijd van het zwembad in.")]
        public TimeOnly? OpensAt { get; set; }

        [Required(ErrorMessage = "Vul de sluitingstijd van het zwembad in.")]
        public TimeOnly? ClosesAt { get; set; }

        [Required(ErrorMessage = "Vul de lengte van een zwemblok in.")]
        [Range(15, 480, ErrorMessage = "Een zwemblok duurt tussen 15 en 480 minuten.")]
        public int? SlotMinutes { get; set; }

        [Required(ErrorMessage = "Vul de capaciteit per zwemblok in.")]
        [Range(0, 1000, ErrorMessage = "De capaciteit per zwemblok moet tussen 0 en 1000 personen liggen.")]
        public int? Capacity { get; set; }

        // Sent again as true after the beheerder has seen which reservations are cancelled.
        public bool ConfirmAffectedReservations { get; set; }
    }
}
