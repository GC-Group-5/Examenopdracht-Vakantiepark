using System.Globalization;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Reservations;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Services
{
    // US-49: the note lands in the change log, so the detail page shows who wrote it and when.
    public class CheckOutService : ICheckOutService
    {
        public const string NotFoundMessage = "Deze reservering bestaat niet.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        private readonly IBookingRepository BookingRepository;

        public CheckOutService(IBookingRepository bookingRepository)
        {
            BookingRepository = bookingRepository;
        }

        public async Task CheckOutAsync(Guid bookingId, StaffCheckOutRequest request, Guid staffUserId)
        {
            Booking booking = await BookingRepository.GetByIdWithDetailsAsync(bookingId)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            request.Validate(booking);

            booking.Status = BookingState.CheckedOut;
            booking.KeysReturned = true;
            booking.SecurityDepositReturned = request.SecurityDepositReturned;

            // No Id: EF then sees a new row; a set Id on a tracked booking makes it try an UPDATE.
            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = $"Uitgecheckt. Sleutels ingeleverd. Borg terug: {request.SecurityDepositReturned.ToString("C", Dutch)} van {booking.SecurityDeposit.ToString("C", Dutch)}.",
                Reason = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                UserId = staffUserId,
            });

            await BookingRepository.CheckOutAsync(booking);
        }
    }
}
