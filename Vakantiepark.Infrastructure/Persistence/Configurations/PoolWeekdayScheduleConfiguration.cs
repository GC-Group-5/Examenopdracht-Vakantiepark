using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Infrastructure.Persistence.Configurations
{
    public static class PoolWeekdayScheduleConfiguration
    {
        public static void Configure(this EntityTypeBuilder<PoolWeekdaySchedule> builder)
        {
            builder.HasKey(x => x.Id);

            // At most one active rule per weekday.
            builder.HasIndex(x => x.Day)
                .IsUnique()
                .HasFilter("deleted_at IS NULL");
        }
    }
}
