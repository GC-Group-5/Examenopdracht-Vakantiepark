using Vakantiepark.Shared.DTOs.Booking;

namespace Vakantiepark.Shared.DTOs.Reservations
{
    // Everything the guest sees on "Mijn boeking", plus what only staff needs (US-13).
    public class ReservationDetailResponse : MyBookingResponse
    {
        public Guid Id { get; set; }
        public string UnitCode { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        // US-33: the staff member who entered a phone booking; empty for a booking made online.
        public string? BookedByStaffName { get; set; }

        // US-49: filled once the guest is checked out.
        public bool KeysReturned { get; set; }
        public decimal? SecurityDepositReturned { get; set; }

        // US-32: empty until the guests leave; afterwards how far the cleaning of the unit is.
        public string? CleaningStatus { get; set; }
        public string? CleanedBy { get; set; }
        public DateTime? CleanedAt { get; set; }

        // US-48: what still has to happen before check-in; empty when everything is ready.
        public bool CanCheckIn { get; set; }
        public List<string> CheckInOpenPoints { get; set; } = [];

        // The remainder can only be paid once every person's name and birth date is known.
        public bool TravellerDetailsComplete { get; set; }

        // US-47: newest first.
        public List<PaymentResponse> Payments { get; set; } = [];

        // Newest first (US-14).
        public List<BookingChangeResponse> Changes { get; set; } = [];
    }
}
