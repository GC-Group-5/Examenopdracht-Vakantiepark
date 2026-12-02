using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-24: the reservation comes from the address, the new moment from this request;
    // the booking comes from the guest's login.
    public class MoveSwimReservationRequest
    {
        [Required(ErrorMessage = "Kies een ander zwemmoment.")]
        public Guid? TargetSwimSlotId { get; set; }
    }
}
