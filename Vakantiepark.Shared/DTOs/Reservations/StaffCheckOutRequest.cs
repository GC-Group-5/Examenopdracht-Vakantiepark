using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Reservations
{
    // US-49: what reception fills in when the guest leaves. The server checks the deposit against the booking.
    public class StaffCheckOutRequest
    {
        public bool KeysReturned { get; set; }

        public decimal SecurityDepositReturned { get; set; }

        [StringLength(500, ErrorMessage = "De notitie mag maximaal 500 tekens zijn.")]
        public string? Note { get; set; }
    }
}
