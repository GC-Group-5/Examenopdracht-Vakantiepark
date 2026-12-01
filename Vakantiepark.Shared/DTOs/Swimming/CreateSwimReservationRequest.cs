using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Swimming
{
    public class CreateSwimReservationRequest
    {
        [Range(1, 20, ErrorMessage = "Kies tussen 1 en 20 personen.")]
        public int NumberOfPeople { get; set; }
    }
}
