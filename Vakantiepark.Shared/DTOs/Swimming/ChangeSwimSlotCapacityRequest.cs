using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-25: only a beheerder changes the capacity of a slot, always with a reason (maintenance, staff shortage).
    public class ChangeSwimSlotCapacityRequest
    {
        public const int MaximumCapacity = 500;
        public const int MaximumReasonLength = 500;

        [Range(0, MaximumCapacity, ErrorMessage = "Vul een capaciteit van 0 tot en met {2} personen in.")]
        public int Capacity { get; set; }

        [Required(ErrorMessage = "Vul de reden van de wijziging in.")]
        [StringLength(MaximumReasonLength, ErrorMessage = "De reden mag maximaal {1} tekens zijn.")]
        public string Reason { get; set; } = string.Empty;
    }
}
