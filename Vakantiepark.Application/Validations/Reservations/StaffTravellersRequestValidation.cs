using Vakantiepark.Application.Validations.Booking;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Validations.Reservations
{
    // US-48: the same rules for fellow travellers as when booking; after check-out nothing changes any more.
    public static class StaffTravellersRequestValidation
    {
        public const string ClosedMessage = "Bij een geannuleerde of uitgecheckte boeking kunnen de reisgenoten niet meer worden aangepast.";

        public static void Validate(this StaffTravellersRequest request, Vakantiepark.Domain.Entities.Booking booking, DateOnly today)
        {
            if (booking.DeletedAt is not null || booking.Status == BookingState.CheckedOut)
                throw new ArgumentException(ClosedMessage);

            CreateBookingRequestValidation.ValidateCoTravellers(booking.NumberOfGuests, request.CoTravellers, today);
        }
    }
}
