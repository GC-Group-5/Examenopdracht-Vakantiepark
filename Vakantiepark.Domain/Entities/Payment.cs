using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // US-47: money a staff member has received for a booking. There is no online payment: the guest
    // transfers the deposit or pays at the park, and a staff member records it here.
    public class Payment : IEntity
    {
        public Guid Id { get; set; }
        public decimal Amount { get; set; }
        public PaymentKind Kind { get; set; }
        public DateOnly PaidOn { get; set; }
        public string? Note { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }

        // Navigation Keys
        public Guid BookingId { get; set; }

        // The staff member who recorded the payment.
        public Guid UserId { get; set; }

        // Navigation Properties
        public Booking Booking { get; set; } = null!;
        public User User { get; set; } = null!;
    }
}
