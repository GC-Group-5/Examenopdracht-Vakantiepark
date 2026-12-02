using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Validations.Reservations
{
    // US-48: checking in is only possible during the stay; anything still open has to be confirmed.
    public static class StaffCheckInRequestValidation
    {
        public const string CancelledMessage = "Een geannuleerde boeking kan niet worden ingecheckt.";
        public const string AlreadyCheckedInMessage = "Deze gast is al ingecheckt.";
        public const string CheckedOutMessage = "Deze gast is al uitgecheckt.";
        public const string StayOverMessage = "Het verblijf is al voorbij; inchecken kan niet meer.";
        public const string ConfirmOpenPointsMessage = "Er staat nog iets open. Bevestig dat je de gast toch wilt inchecken.";

        // Fully qualified: inside Validations, "Booking" is the namespace Validations.Booking.
        public static void Validate(this StaffCheckInRequest request, Vakantiepark.Domain.Entities.Booking booking, DateOnly today, List<string> openPoints)
        {
            if (booking.DeletedAt is not null)
                throw new ArgumentException(CancelledMessage);

            if (booking.Status == BookingState.CheckedIn)
                throw new ArgumentException(AlreadyCheckedInMessage);

            if (booking.Status == BookingState.CheckedOut)
                throw new ArgumentException(CheckedOutMessage);

            if (today < booking.ArrivalDate)
                throw new ArgumentException($"Inchecken kan pas vanaf de aankomstdatum ({booking.ArrivalDate:dd-MM-yyyy}).");

            if (today >= booking.DepartureDate)
                throw new ArgumentException(StayOverMessage);

            if (openPoints.Count > 0 && !request.ConfirmOpenPoints)
                throw new ArgumentException(ConfirmOpenPointsMessage);
        }
    }
}
