using System.Globalization;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Validations.Reservations
{
    // US-49: checking out is only possible after checking in (US-48); a lower deposit needs a note about the damage.
    public static class StaffCheckOutRequestValidation
    {
        public const string NotCheckedInMessage = "Alleen een ingecheckte boeking kan worden uitgecheckt.";
        public const string KeysNotReturnedMessage = "Vink aan dat de sleutels zijn ingeleverd.";
        public const string NoteRequiredMessage = "Bij een lagere borg is een notitie over de schade verplicht.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        // Fully qualified: inside Validations, "Booking" is the namespace Validations.Booking.
        public static void Validate(this StaffCheckOutRequest request, Vakantiepark.Domain.Entities.Booking booking)
        {
            if (booking.Status != BookingState.CheckedIn || booking.DeletedAt is not null)
                throw new ArgumentException(NotCheckedInMessage);

            if (!request.KeysReturned)
                throw new ArgumentException(KeysNotReturnedMessage);

            if (request.SecurityDepositReturned < 0m || request.SecurityDepositReturned > booking.SecurityDeposit)
                throw new ArgumentException($"Het bedrag van de borg moet tussen {0m.ToString("C", Dutch)} en {booking.SecurityDeposit.ToString("C", Dutch)} liggen.");

            if (request.SecurityDepositReturned < booking.SecurityDeposit && string.IsNullOrWhiteSpace(request.Note))
                throw new ArgumentException(NoteRequiredMessage);
        }
    }
}
