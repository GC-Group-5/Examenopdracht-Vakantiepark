using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    public class SwimReservation : IEntity
    {
        public Guid Id { get; set; }
        public int NumberOfPeople { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }

        // Navigation Keys
        public Guid SwimSlotId { get; set; }
        public Guid BookingId { get; set; }

        // Navigation Properties
        public SwimSlot SwimSlot { get; set; } = null!;
        public Booking Booking { get; set; } = null!;
    }
}
