using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Accommodation;

namespace Vakantiepark.Application.Extensions
{
    // Zones as the search (US-06) and the beheer screen (US-31) show them.
    public static class ZoneExtensions
    {
        public static IEnumerable<Zone> InDisplayOrder(this IEnumerable<Zone> zones)
            => zones.OrderBy(zone => zone.Category).ThenBy(zone => zone.Name);

        // ZoneResponse adds the number of accommodations to the search option, so both are filled here.
        public static T ToResponse<T>(this Zone zone) where T : ZoneOptionResponse, new()
            => new T
            {
                Id = zone.Id,
                Name = zone.Name,
                Category = zone.Category.ToString(),
            };
    }
}
