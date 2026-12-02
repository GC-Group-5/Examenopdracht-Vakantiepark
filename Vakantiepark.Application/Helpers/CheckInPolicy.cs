using System.Globalization;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;

namespace Vakantiepark.Application.Helpers
{
    // US-48: when a guest can be checked in, and what reception should still sort out first.
    // Shared by the reservation page (the list at the top) and the check-in itself.
    public static class CheckInPolicy
    {
        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        // A booking that is neither cancelled nor checked in or out yet.
        public static bool IsBeforeCheckIn(Booking booking)
            => booking.DeletedAt is null
                && booking.Status is BookingState.AwaitingDeposit or BookingState.Confirmed;

        // From the arrival day until the day before departure.
        public static bool CanCheckIn(Booking booking, DateOnly today)
            => IsBeforeCheckIn(booking)
                && booking.ArrivalDate <= today
                && today < booking.DepartureDate;

        // Needs the booking's Guests and Payments loaded.
        public static List<string> OpenPoints(Booking booking, bool unitClean)
        {
            List<string> points = [];

            decimal outstanding = PaymentTotals.Outstanding(booking);
            if (outstanding > 0m)
                points.Add($"Nog {outstanding.ToString("C", Dutch)} openstaand.");

            decimal securityDepositOpen = booking.SecurityDeposit - PaymentTotals.SecurityDepositPaid(booking);
            if (securityDepositOpen > 0m)
                points.Add($"Borg nog niet ontvangen: {securityDepositOpen.ToString("C", Dutch)}.");

            int withoutName = MissingNames(booking);
            if (withoutName > 0)
                points.Add(withoutName == 1 ? "1 reisgenoot zonder naam." : $"{withoutName} reisgenoten zonder naam.");

            int withoutBirthDate = MissingBirthDates(booking);
            if (withoutBirthDate > 0)
                points.Add(withoutBirthDate == 1 ? "1 persoon zonder geboortedatum." : $"{withoutBirthDate} personen zonder geboortedatum.");

            if (!unitClean)
                points.Add("Het verblijf is nog niet schoon.");

            return points;
        }

        // The price is only final when everyone's age is known (tourist tax), so the remainder waits for this (US-47).
        public static bool HasAllTravellerDetails(Booking booking)
            => MissingNames(booking) == 0 && MissingBirthDates(booking) == 0;

        public static int MissingNames(Booking booking)
            => Math.Max(0, booking.NumberOfGuests - booking.Guests.Count(guest => !string.IsNullOrWhiteSpace(guest.Name)));

        public static int MissingBirthDates(Booking booking)
            => booking.Guests.Count(guest => !string.IsNullOrWhiteSpace(guest.Name) && guest.BirthDate is null);

        // Clean when the last guests who left the unit before this arrival had it cleaned (US-32).
        // Not judged yet while those guests have not left (an arrival weeks ahead), nor when nobody stayed there before.
        public static async Task<bool> IsUnitCleanAsync(Booking booking, DateOnly today, IBookingRepository bookingRepository, ICleaningRepository cleaningRepository)
        {
            Booking? previous = await bookingRepository.GetPreviousDepartureAsync(booking.AccommodationUnitId, booking.ArrivalDate, booking.Id);
            if (previous is null || previous.DepartureDate > today)
                return true;

            Cleaning? cleaning = await cleaningRepository.GetByBookingIdAsync(previous.Id);
            return cleaning?.Status == CleaningStatus.Clean;
        }
    }
}
