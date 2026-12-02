using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Park
{
    // US-28: what staff sets when they add or change a facility. Activities are not managed here.
    // The lengths match the columns in ParkFacilityConfiguration.
    public class ParkFacilityUpsertRequest
    {
        [Required(ErrorMessage = "Geef een naam voor het onderdeel.")]
        [StringLength(80, ErrorMessage = "De naam mag maximaal 80 tekens zijn.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Geef een beschrijving voor het onderdeel.")]
        [StringLength(500, ErrorMessage = "De beschrijving mag maximaal 500 tekens zijn.")]
        public string Description { get; set; } = string.Empty;

        // FoodAndDrink, Supermarket or Facility.
        [Required(ErrorMessage = "Kies een categorie.")]
        public string Category { get; set; } = string.Empty;

        [Required(ErrorMessage = "Geef een locatie voor het onderdeel.")]
        [StringLength(80, ErrorMessage = "De locatie mag maximaal 80 tekens zijn.")]
        public string Location { get; set; } = string.Empty;

        // Empty means the template photo.
        [StringLength(200, ErrorMessage = "Het adres van de foto mag maximaal 200 tekens zijn.")]
        public string PhotoUrl { get; set; } = string.Empty;

        [StringLength(200, ErrorMessage = "De extra regel mag maximaal 200 tekens zijn.")]
        public string? ExtraRule { get; set; }

        // One row per weekday; a row without times is closed.
        public List<FacilityDayRequest> Days { get; set; } = [];
    }
}
