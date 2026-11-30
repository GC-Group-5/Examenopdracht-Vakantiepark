using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Services
{
    // US-22: a guest with an active booking sees the swim slots during his stay and how many places are left.
    // US-23: and reserves places in a slot for (part of) his party.
    public class SwimSlotService : ISwimSlotService
    {
        public const string SlotNotFoundMessage = "Dit zwemmoment bestaat niet.";
        public const string SlotFullMessage = "Er is niet genoeg plek meer in dit zwemmoment. Kies minder personen of een ander moment.";

        private readonly ISwimSlotRepository SwimSlotRepository;
        private readonly ISwimReservationRepository SwimReservationRepository;
        private readonly IBookingRepository BookingRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly TimeProvider TimeProvider;

        public SwimSlotService(
            ISwimSlotRepository swimSlotRepository,
            ISwimReservationRepository swimReservationRepository,
            IBookingRepository bookingRepository,
            IRepository<ParkSettings> parkSettingsRepository,
            TimeProvider timeProvider)
        {
            SwimSlotRepository = swimSlotRepository;
            SwimReservationRepository = swimReservationRepository;
            BookingRepository = bookingRepository;
            ParkSettingsRepository = parkSettingsRepository;
            TimeProvider = timeProvider;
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

        public async Task<SwimDayResponse> GetByDateAsync(Guid bookingId, DateOnly date)
        {
            Booking booking = await GetBookingAsync(bookingId);
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            date.ValidateSwimDate(booking.ArrivalDate, booking.DepartureDate, DateOnly.FromDateTime(parkNow.DateTime));

            return await GetDayAsync(booking, date, parkNow);
        }

        public async Task<SwimDayResponse> ReserveAsync(Guid bookingId, Guid swimSlotId, CreateSwimReservationRequest request)
        {
            Booking booking = await GetBookingAsync(bookingId);
            SwimSlot slot = await SwimSlotRepository.GetByIdAsync(swimSlotId)
                ?? throw new KeyNotFoundException(SlotNotFoundMessage);
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            request.Validate(slot, booking, parkNow);

            SwimReservation reservation = new SwimReservation()
            {
                BookingId = booking.Id,
                SwimSlotId = slot.Id,
                NumberOfPeople = request.NumberOfPeople,
            };
            SwimReservationResult result = await SwimReservationRepository.TryReserveAsync(reservation, booking.NumberOfGuests);

            if (result == SwimReservationResult.SlotFull)
                throw new ArgumentException(SlotFullMessage);

            if (result == SwimReservationResult.DailyLimitReached)
                throw new ArgumentException($"Per dag kun je in totaal {booking.NumberOfGuests} plekken reserveren, zoveel personen als er op je boeking staan. Kies minder personen.");

            return await GetDayAsync(booking, slot.Date, parkNow);
        }

        // The places left for the booking: as many as there are guests, minus what is already reserved that day.
        private async Task<SwimDayResponse> GetDayAsync(Booking booking, DateOnly date, DateTimeOffset parkNow)
        {
            List<SwimSlot> slots = (await GetOrCreateSlotsAsync(date))
                .Where(slot => slot.IsAvailableTo(booking, parkNow))
                .ToList();
            Dictionary<Guid, int> reservedBySlot = await SwimReservationRepository.GetReservedPlacesBySlotAsync(slots.Select(slot => slot.Id).ToList());
            int reservedByBooking = await SwimReservationRepository.GetReservedPlacesForBookingOnAsync(booking.Id, date);

            return new SwimDayResponse()
            {
                Date = date,
                Slots = slots
                    .Select(slot => slot.ToResponse(reservedBySlot.GetValueOrDefault(slot.Id)))
                    .ToList(),
                PlacesLeftForBooking = Math.Max(booking.NumberOfGuests - reservedByBooking, 0),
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
    }
}
