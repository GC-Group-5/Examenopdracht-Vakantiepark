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

            // Reservations are history of a stay; neither the booking nor the slot is deleted while they refer to it.
            builder.HasOne(x => x.Booking)
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.SwimSlot)
                .WithMany()
                .HasForeignKey(x => x.SwimSlotId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
