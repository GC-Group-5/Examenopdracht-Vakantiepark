using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Infrastructure.Persistence.Configurations
{
    public static class PoolScheduleExceptionConfiguration
    {
        public static void Configure(this EntityTypeBuilder<PoolScheduleException> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            builder.HasIndex(x => new { x.StartDate, x.EndDate });
        }
    }
}
