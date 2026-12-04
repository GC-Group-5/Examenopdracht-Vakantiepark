using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Infrastructure.Persistence.Configurations
{
    public static class PetFeeRateConfiguration
    {
        public static void Configure(this EntityTypeBuilder<PetFeeRate> builder)
        {
            builder.HasIndex(rate => rate.ValidFrom).IsUnique();
            builder.Property(rate => rate.AmountPerPetPerNight).HasPrecision(18, 2);
        }
    }
}
