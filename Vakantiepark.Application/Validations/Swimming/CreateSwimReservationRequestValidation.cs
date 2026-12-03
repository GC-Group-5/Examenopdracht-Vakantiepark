using Vakantiepark.Application.Extensions;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Validations.Swimming
{
    // US-23: capacity and the daily limit are checked again while saving (TryReserveAsync), because only
    // the database can see a reservation made at the same moment.
    public static class CreateSwimReservationRequestValidation
    {
        public const string NotDuringStayMessage = "Dit zwemmoment valt niet binnen je verblijf of is al begonnen. Kies een ander moment.";

        // US-23/US-24: reserving and moving share this limit message; only the advice at the end differs.
        public static string DailyLimitMessage(int numberOfGuests)
            => $"Per dag kun je in totaal {(numberOfGuests == 1 ? "1 plek" : $"{numberOfGuests} plekken")} reserveren, zoveel personen als er op je boeking staan.";

        // Fully qualified: inside Validations, "Booking" is the namespace Validations.Booking.
        public static void Validate(this CreateSwimReservationRequest request, Vakantiepark.Domain.Entities.SwimSlot slot, Vakantiepark.Domain.Entities.Booking booking, DateTimeOffset parkNow)
        {
            if (request.NumberOfPeople < 1)
                throw new ArgumentException("Kies met hoeveel personen je komt zwemmen.");

            if (request.NumberOfPeople > booking.NumberOfGuests)
                throw new ArgumentException($"Er staan {booking.NumberOfGuests} personen op je boeking. Meer personen kun je niet reserveren.");

            if (!slot.IsAvailableTo(booking, parkNow))
                throw new ArgumentException(NotDuringStayMessage);
        }
    }
}
