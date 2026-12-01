using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Infrastructure.Persistence.Configurations
{
    public static class SwimReservationConfiguration
    {
        public static void Configure(this EntityTypeBuilder<SwimReservation> builder)
        {
            builder.HasKey(x => x.Id);

            builder.HasIndex(x => new { x.BookingId, x.SwimSlotId })
                .IsUnique()
                .HasFilter("deleted_at IS NULL");

            builder.HasOne(x => x.SwimSlot)
                .WithMany(x => x.Reservations)
                .HasForeignKey(x => x.SwimSlotId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Booking)
                .WithMany(x => x.SwimReservations)
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
