using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Park
{
    public class AddPetFeeRateRequest
    {
        [Required(ErrorMessage = "Vul het bedrag per huisdier per nacht in.")]
        [Range(typeof(decimal), "0", "1000", ErrorMessage = "De huisdiervergoeding mag niet negatief zijn.")]
        public decimal? AmountPerPetPerNight { get; set; }

        [Required(ErrorMessage = "Vul de ingangsdatum in.")]
        public DateOnly? ValidFrom { get; set; }
    }
}
