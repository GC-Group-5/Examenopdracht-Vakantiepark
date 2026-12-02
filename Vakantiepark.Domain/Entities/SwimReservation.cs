using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // US-23: places in one swim slot for the party of one booking. A booking may spread its places over
    // the slots of a day, but never more places that day than there are guests on the booking.
    public class SwimReservation : IEntity
    {
        public Guid Id { get; set; }
        public int NumberOfPeople { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }

        // Navigation Keys
        public Guid BookingId { get; set; }
        public Guid SwimSlotId { get; set; }

        // Navigation Properties
        public Booking Booking { get; set; } = null!;
        public SwimSlot SwimSlot { get; set; } = null!;
    }
}
