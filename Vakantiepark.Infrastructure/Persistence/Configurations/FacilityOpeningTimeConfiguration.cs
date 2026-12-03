using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Infrastructure.Persistence.Configurations
{
    public static class FacilityOpeningTimeConfiguration
    {
        public static void Configure(this EntityTypeBuilder<FacilityOpeningTime> builder)
        {
            // A facility has each weekday exactly once; the FK to ParkFacility follows the naming convention.
            builder.HasIndex(times => new { times.FacilityId, times.Day }).IsUnique();
        }
    }
}
