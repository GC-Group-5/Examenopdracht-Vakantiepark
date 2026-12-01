using System.Globalization;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Services
{
    // US-22: a guest with an active booking sees the swim slots during his stay and how many places are left.
    public class SwimSlotService : ISwimSlotService
    {
        private readonly ISwimSlotRepository SwimSlotRepository;
        private readonly IBookingRepository BookingRepository;
        private readonly IRepository<SwimReservation> SwimReservationRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly TimeProvider TimeProvider;
        private readonly IEmailSender EmailSender;

        public SwimSlotService(
            ISwimSlotRepository swimSlotRepository,
            IBookingRepository bookingRepository,
            IRepository<SwimReservation> swimReservationRepository,
            IRepository<ParkSettings> parkSettingsRepository,
            TimeProvider timeProvider,
            IEmailSender emailSender)
        {
            SwimSlotRepository = swimSlotRepository;
            BookingRepository = bookingRepository;
            SwimReservationRepository = swimReservationRepository;
            ParkSettingsRepository = parkSettingsRepository;
            TimeProvider = timeProvider;
            EmailSender = emailSender;
        }

        // Days of the stay that still have a slot to choose; worked out from the settings, so nothing is stored yet.
        public async Task<List<DateOnly>> GetDaysAsync(Guid bookingId)
        {
            Booking booking = await GetBookingAsync(bookingId);
            ParkSettings settings = await GetSettingsAsync();
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            List<DateOnly> days = [];
            for (DateOnly date = booking.ArrivalDate; date <= booking.DepartureDate; date = date.AddDays(1))
            {
                if (settings.CreateSwimSlots(date).Any(slot => slot.IsAvailableTo(booking, parkNow)))
                    days.Add(date);
            }

            return days;
        }

        public async Task<List<SwimSlotResponse>> GetByDateAsync(Guid bookingId, DateOnly date)
        {
            Booking booking = await GetBookingAsync(bookingId);
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            date.ValidateSwimDate(booking.ArrivalDate, booking.DepartureDate, DateOnly.FromDateTime(parkNow.DateTime));

            await GetOrCreateSlotsAsync(date);
            List<SwimSlot> slots = await SwimSlotRepository.GetByDateWithReservationsAsync(date);
            int alreadyReservedToday = slots
                .SelectMany(slot => slot.Reservations)
                .Where(reservation => reservation.DeletedAt is null
                    && reservation.Booking.DeletedAt is null
                    && reservation.BookingId == bookingId)
                .Sum(reservation => reservation.NumberOfPeople);
            int remainingPartyPlacesToday = Math.Max(0, booking.NumberOfGuests - alreadyReservedToday);

            return slots
                .Where(slot => slot.IsAvailableTo(booking, parkNow))
                .Select(slot => slot.ToResponse(bookingId, remainingPartyPlacesToday))
                .ToList();
        }

        public async Task ReserveAsync(Guid bookingId, Guid slotId, CreateSwimReservationRequest request)
        {
            Booking booking = await GetBookingAsync(bookingId);
            if (request.NumberOfPeople < 1 || request.NumberOfPeople > booking.NumberOfGuests)
                throw new ArgumentException($"Kies een aantal personen tussen 1 en {booking.NumberOfGuests}.");

            SwimSlot slot = await SwimSlotRepository.GetByIdAsync(slotId)
                ?? throw new KeyNotFoundException("Dit zwemmoment is niet gevonden.");
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            if (!slot.IsAvailableTo(booking, parkNow))
                throw new ArgumentException("Dit zwemmoment valt niet tijdens je verblijf of is al begonnen.");

            SwimReservationAttempt result = await SwimSlotRepository.TryAddReservationAsync(new SwimReservation
            {
                Id = Guid.NewGuid(),
                SwimSlotId = slotId,
                BookingId = bookingId,
                NumberOfPeople = request.NumberOfPeople,
            });

            switch (result)
            {
                case SwimReservationAttempt.Created:
                    await SendReservationConfirmationAsync(booking, slot, request.NumberOfPeople);
                    return;
                case SwimReservationAttempt.CapacityReached:
                    throw new ArgumentException("Er zijn niet genoeg plaatsen over voor het gekozen aantal personen.");
                case SwimReservationAttempt.DailyLimitReached:
                    throw new ArgumentException("Je kunt op één dag maximaal het aantal personen van je boeking reserveren.");
                case SwimReservationAttempt.AlreadyReserved:
                    throw new ArgumentException("Je hebt dit zwemmoment al gereserveerd.");
                case SwimReservationAttempt.SlotNotFound:
                    throw new KeyNotFoundException("Dit zwemmoment is niet gevonden.");
                case SwimReservationAttempt.BookingNotFound:
                    throw new KeyNotFoundException("Je boeking is niet gevonden of geannuleerd.");
                default:
                    throw new InvalidOperationException("De reservering kon niet worden verwerkt.");
            }
        }

        public async Task CancelReservationAsync(Guid reservationId, Guid? bookingId)
        {
            SwimReservation reservation = await SwimSlotRepository.GetReservationWithDetailsAsync(reservationId)
                ?? throw new KeyNotFoundException("De zwembadreservering is niet gevonden.");

            if (bookingId is Guid guestBookingId && reservation.BookingId != guestBookingId)
                throw new KeyNotFoundException("De zwembadreservering is niet gevonden.");

            await SwimReservationRepository.DeleteAsync(reservation);
            await SendReservationCancellationAsync(reservation);
        }

        public async Task<List<SwimManagementSlotResponse>> GetManagementByDateAsync(DateOnly date)
        {
            await GetOrCreateSlotsAsync(date);
            List<SwimSlot> slots = await SwimSlotRepository.GetByDateWithReservationsAsync(date);

            return slots
                .Select(slot => slot.ToManagementResponse())
                .ToList();
        }

        public async Task<SwimManagementSlotResponse> UpdateCapacityAsync(Guid slotId, ChangeSwimSlotCapacityRequest request)
        {
            if (request.Capacity < 0 || request.Capacity > 10000)
                throw new ArgumentException("De capaciteit moet tussen 0 en 10.000 personen liggen.");

            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
                throw new ArgumentException("Vul een reden van maximaal 500 tekens voor de capaciteitswijziging in.");

            SwimSlot slot = await SwimSlotRepository.GetByIdAsync(slotId)
                ?? throw new KeyNotFoundException("Dit zwemmoment is niet gevonden.");
            string reason = request.Reason.Trim();
            int occupiedPeople = await SwimSlotRepository.UpdateCapacityAsync(slotId, request.Capacity, reason)
                ?? throw new KeyNotFoundException("Dit zwemmoment is niet gevonden.");

            slot.Capacity = request.Capacity;
            slot.CapacityChangeReason = reason;

            return new SwimManagementSlotResponse
            {
                Id = slot.Id,
                Date = slot.Date,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity,
                OccupiedPeople = occupiedPeople,
                GuestsOverCapacity = Math.Max(0, occupiedPeople - slot.Capacity),
                CapacityChangeReason = slot.CapacityChangeReason,
            };
        }

        private async Task<List<SwimSlot>> GetOrCreateSlotsAsync(DateOnly date)
        {
            List<SwimSlot> slots = await SwimSlotRepository.GetByDateAsync(date);
            if (slots.Count > 0)
                return slots;

            List<SwimSlot> newSlots = (await GetSettingsAsync()).CreateSwimSlots(date);
            if (await SwimSlotRepository.TryAddRangeAsync(newSlots))
                return newSlots;

            return await SwimSlotRepository.GetByDateAsync(date);
        }

        // A cancelled booking is soft-deleted and therefore not found: only active bookings may swim.
        private async Task<Booking> GetBookingAsync(Guid bookingId)
            => await BookingRepository.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException("Je boeking is niet gevonden of geannuleerd.");

        private async Task<ParkSettings> GetSettingsAsync()
            => (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

        private async Task SendReservationConfirmationAsync(Booking booking, SwimSlot slot, int numberOfPeople)
        {
            CultureInfo dutch = CultureInfo.GetCultureInfo("nl-NL");
            RenderedEmail email = EmailTemplate.Render(EmailTemplate.SwimmingReservationConfirmation, new Dictionary<string, string>
            {
                ["Name"] = booking.Name,
                ["BookingNumber"] = booking.BookingNumber,
                ["Date"] = slot.Date.ToString("dddd d MMMM yyyy", dutch),
                ["StartTime"] = slot.StartTime.ToString("HH:mm", dutch),
                ["EndTime"] = slot.EndTime.ToString("HH:mm", dutch),
                ["NumberOfPeople"] = numberOfPeople.ToString(dutch),
            });

            await EmailSender.SendAsync(
                booking.Email,
                $"Bevestiging zwembadreservering {booking.BookingNumber}",
                email.HtmlBody,
                email.TextBody);
        }

        private async Task SendReservationCancellationAsync(SwimReservation reservation)
        {
            CultureInfo dutch = CultureInfo.GetCultureInfo("nl-NL");
            RenderedEmail email = EmailTemplate.Render(EmailTemplate.SwimmingReservationCancellation, new Dictionary<string, string>
            {
                ["Name"] = reservation.Booking.Name,
                ["BookingNumber"] = reservation.Booking.BookingNumber,
                ["Date"] = reservation.SwimSlot.Date.ToString("dddd d MMMM yyyy", dutch),
                ["StartTime"] = reservation.SwimSlot.StartTime.ToString("HH:mm", dutch),
                ["EndTime"] = reservation.SwimSlot.EndTime.ToString("HH:mm", dutch),
                ["NumberOfPeople"] = reservation.NumberOfPeople.ToString(dutch),
            });

            await EmailSender.SendAsync(
                reservation.Booking.Email,
                $"Annulering zwembadreservering {reservation.Booking.BookingNumber}",
                email.HtmlBody,
                email.TextBody);
        }
    }
}
