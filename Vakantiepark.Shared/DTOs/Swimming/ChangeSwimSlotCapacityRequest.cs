using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    public class ChangeSwimSlotCapacityRequest
    {
        [Range(0, 10000, ErrorMessage = "De capaciteit moet tussen 0 en 10.000 personen liggen.")]
        public int Capacity { get; set; }

        [Required(ErrorMessage = "Vul een reden voor de capaciteitswijziging in.")]
        [StringLength(500, ErrorMessage = "De reden mag maximaal 500 tekens bevatten.")]
        public string Reason { get; set; } = string.Empty;
    }
}
