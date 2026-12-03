using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // Park information for guests (US-20): a restaurant, the shop, a facility or an activity.
    // Facilities have opening times per weekday (US-28); an activity has one start and end instead.
    public class ParkFacility : IEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public ParkFacilityCategory Category { get; set; }
        public string Location { get; set; } = string.Empty;
        public string PhotoUrl { get; set; } = string.Empty;

        // Free extra line shown under the times, like "keuken sluit om 21:30".
        public string? ExtraRule { get; set; }

        // US-28: opening times per weekday; a day without times is closed.
        public List<FacilityOpeningTime> OpeningTimes { get; set; } = [];

        // UTC, only for activities.
        public DateTime? StartsAt { get; set; }
        public DateTime? EndsAt { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
