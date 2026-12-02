using System.Globalization;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Reservations;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Services
{
    // US-48: like check-out (US-49), every step lands in the change log with who did it.
    public class CheckInService : ICheckInService
    {
        public const string NotFoundMessage = "Deze reservering bestaat niet.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        private readonly IBookingRepository BookingRepository;
        private readonly ICleaningRepository CleaningRepository;
        private readonly TimeProvider TimeProvider;

        public CheckInService(IBookingRepository bookingRepository, ICleaningRepository cleaningRepository, TimeProvider timeProvider)
        {
            BookingRepository = bookingRepository;
            CleaningRepository = cleaningRepository;
            TimeProvider = timeProvider;
        }

        public async Task CheckInAsync(Guid bookingId, StaffCheckInRequest request, Guid staffUserId)
        {
            Booking booking = await GetBookingAsync(bookingId);
            DateOnly today = TimeProvider.GetToday();
            bool unitClean = await CheckInPolicy.IsUnitCleanAsync(booking, today, BookingRepository, CleaningRepository);
            List<string> openPoints = CheckInPolicy.OpenPoints(booking, unitClean);

            request.Validate(booking, today, openPoints);

            booking.Status = BookingState.CheckedIn;

            // No Id: EF then sees a new row; a set Id on a tracked booking makes it try an UPDATE.
            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = openPoints.Count == 0
                    ? "Ingecheckt."
                    : "Ingecheckt terwijl er nog iets openstond: " + string.Join(" ", openPoints),
                Reason = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                UserId = staffUserId,
            });

            await BookingRepository.CheckInAsync(booking);
        }

        // Reception fills in the real party at the desk; the tourist tax follows the ages and the deposit the
        // new total, at the percentage agreed when booking. The rest of the price was fixed when booking and
        // stays the same, even if the park's prices have changed since (US-47).
        public async Task UpdateTravellersAsync(Guid bookingId, StaffTravellersRequest request, Guid staffUserId)
        {
            Booking booking = await GetBookingAsync(bookingId);
            request.Validate(booking, TimeProvider.GetToday());

            int childrenUnder12 = request.CoTravellers.CountChildrenUnder12(booking.ArrivalDate);
            decimal oldTotalPrice = booking.TotalPrice;
            decimal touristTax = RecalculateTouristTax(booking, childrenUnder12);

            booking.TotalPrice += touristTax - booking.TouristTax;
            booking.TouristTax = touristTax;
            booking.Deposit = RecalculateDeposit(booking.Deposit, oldTotalPrice, booking.TotalPrice);
            booking.NumberOfChildrenUnder12 = childrenUnder12;

            List<BookingGuest> coTravellers = request.CoTravellers.ToGuests();
            string description = $"Reisgenoten bijgewerkt: {coTravellers.Count + 1} van {booking.NumberOfGuests} personen met naam.";
            if (booking.TotalPrice != oldTotalPrice)
                description += $" Nieuwe prijs {booking.TotalPrice.ToString("C", Dutch)} (was {oldTotalPrice.ToString("C", Dutch)}).";

            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = description,
                UserId = staffUserId,
            });

            // The dates and unit do not change, so the overlap check cannot fail here.
            await BookingRepository.TryUpdateAsync(booking, coTravellers);
        }

        // The tax per taxed person follows from the booking itself; the main booker is always taxed, so never zero.
        private static decimal RecalculateTouristTax(Booking booking, int childrenUnder12)
        {
            int oldTaxed = booking.NumberOfGuests - booking.NumberOfChildrenUnder12;
            int newTaxed = booking.NumberOfGuests - childrenUnder12;
            if (oldTaxed <= 0 || oldTaxed == newTaxed)
                return booking.TouristTax;

            return Math.Round(booking.TouristTax / oldTaxed * newTaxed, 2, MidpointRounding.AwayFromZero);
        }

        private static decimal RecalculateDeposit(decimal deposit, decimal oldTotalPrice, decimal newTotalPrice)
        {
            if (oldTotalPrice <= 0m || oldTotalPrice == newTotalPrice)
                return deposit;

            return Math.Round(deposit / oldTotalPrice * newTotalPrice, 2, MidpointRounding.AwayFromZero);
        }

        private async Task<Booking> GetBookingAsync(Guid bookingId)
            => await BookingRepository.GetByIdWithDetailsAsync(bookingId)
                ?? throw new KeyNotFoundException(NotFoundMessage);
    }
}
