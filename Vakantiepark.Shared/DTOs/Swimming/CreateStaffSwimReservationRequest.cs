using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-23/US-33: the reception reserves for a guest who calls, so the booking comes from the booking number.
    public class CreateStaffSwimReservationRequest
    {
        public const int MaximumBookingNumberLength = 20;

        [Required(ErrorMessage = "Vul het boekingsnummer in.")]
        [StringLength(MaximumBookingNumberLength, ErrorMessage = "Een boekingsnummer is maximaal {1} tekens.")]
        public string BookingNumber { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Kies met hoeveel personen de gast komt zwemmen.")]
        public int NumberOfPeople { get; set; }
    }
}
