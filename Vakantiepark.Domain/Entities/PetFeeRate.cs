using Vakantiepark.Domain.Interfaces;

namespace Vakantiepark.Domain.Entities
{
    // US-69: like the tourist tax, a new rate is a new row, so existing bookings keep their price.
    // The rate for a night is the one with the latest ValidFrom on or before that night.
    public class PetFeeRate : IEntity
    {
        public Guid Id { get; set; }
        public decimal AmountPerPetPerNight { get; set; }
        public DateOnly ValidFrom { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }
    }
}
