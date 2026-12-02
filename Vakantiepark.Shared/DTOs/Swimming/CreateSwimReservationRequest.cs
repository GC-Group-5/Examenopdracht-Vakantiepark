using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-23: the slot comes from the address, the booking from the guest's login.
    public class CreateSwimReservationRequest
    {
        [Range(1, int.MaxValue, ErrorMessage = "Kies met hoeveel personen je komt zwemmen.")]
        public int NumberOfPeople { get; set; }
    }
}
