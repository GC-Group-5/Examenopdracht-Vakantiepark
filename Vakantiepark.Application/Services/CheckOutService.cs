using System.Globalization;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Services
{
    // US-49: checking out is only possible after checking in (US-48). The note lands in the change log,
    // so the detail page shows who wrote it and when.
    public class CheckOutService : ICheckOutService
    {
        public const string NotFoundMessage = "Deze reservering bestaat niet.";
        public const string NotCheckedInMessage = "Alleen een ingecheckte boeking kan worden uitgecheckt.";
        public const string KeysNotReturnedMessage = "Vink aan dat de sleutels zijn ingeleverd.";
        public const string NoteRequiredMessage = "Bij een lagere borg is een notitie over de schade verplicht.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        private readonly IBookingRepository BookingRepository;

        public CheckOutService(IBookingRepository bookingRepository)
        {
            BookingRepository = bookingRepository;
        }

        public async Task CheckOutAsync(Guid bookingId, StaffCheckOutRequest request, Guid staffUserId)
        {
            // A cancelled booking has status Cancelled, so the status check also refuses it.
            Booking booking = await BookingRepository.GetByIdWithDetailsAsync(bookingId)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            if (booking.Status != BookingState.CheckedIn || booking.DeletedAt is not null)
                throw new ArgumentException(NotCheckedInMessage);

            if (!request.KeysReturned)
                throw new ArgumentException(KeysNotReturnedMessage);

            if (request.SecurityDepositReturned < 0m || request.SecurityDepositReturned > booking.SecurityDeposit)
                throw new ArgumentException($"Het bedrag van de borg moet tussen {0m.ToString("C", Dutch)} en {booking.SecurityDeposit.ToString("C", Dutch)} liggen.");

            string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            if (request.SecurityDepositReturned < booking.SecurityDeposit && note is null)
                throw new ArgumentException(NoteRequiredMessage);

            booking.Status = BookingState.CheckedOut;
            booking.KeysReturned = true;
            booking.SecurityDepositReturned = request.SecurityDepositReturned;

            // No Id: EF then sees a new row; a set Id on a tracked booking makes it try an UPDATE.
            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = $"Uitgecheckt. Sleutels ingeleverd. Borg terug: {request.SecurityDepositReturned.ToString("C", Dutch)} van {booking.SecurityDeposit.ToString("C", Dutch)}.",
                Reason = note,
                UserId = staffUserId,
            });

            await BookingRepository.CheckOutAsync(booking);
        }
    }
}
