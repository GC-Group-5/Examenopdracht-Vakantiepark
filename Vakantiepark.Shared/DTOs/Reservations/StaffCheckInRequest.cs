using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Reservations
{
    // US-48: checking in with something still open (money, names, cleaning) needs ConfirmOpenPoints.
    public class StaffCheckInRequest
    {
        public bool ConfirmOpenPoints { get; set; }

        [StringLength(500, ErrorMessage = "De notitie mag maximaal 500 tekens zijn.")]
        public string? Note { get; set; }
    }
}
