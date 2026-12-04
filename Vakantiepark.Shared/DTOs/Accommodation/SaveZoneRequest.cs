using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Accommodation
{
    // US-31: what the beheerder sets when adding or changing a zone. The length matches ZoneConfiguration.
    public class SaveZoneRequest
    {
        [Required(ErrorMessage = "Geef een naam voor de zone.")]
        [StringLength(40, ErrorMessage = "De naam mag maximaal 40 tekens zijn.")]
        public string Name { get; set; } = string.Empty;

        // HolidayHome or CampingPitch.
        [Required(ErrorMessage = "Kies een categorie.")]
        public string Category { get; set; } = string.Empty;
    }
}
