using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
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
    // US-58: new slots follow the pool rules for that date (PoolRules); a closed day has no slots.
    public class SwimSlotService : ISwimSlotService
    {
        public const string SlotNotFoundMessage = "Dit zwemmoment bestaat niet.";
        public const string SlotFullMessage = "Er is niet genoeg plek meer in dit zwemmoment. Kies minder personen of een ander moment.";

        private readonly ISwimSlotRepository SwimSlotRepository;
        private readonly ISwimReservationRepository SwimReservationRepository;
        private readonly IBookingRepository BookingRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly IRepository<PoolWeekdaySchedule> WeekdayRepository;
        private readonly IRepository<PoolScheduleException> ExceptionRepository;
        private readonly TimeProvider TimeProvider;

        public SwimSlotService(
            ISwimSlotRepository swimSlotRepository,
            ISwimReservationRepository swimReservationRepository,
            IBookingRepository bookingRepository,
            IRepository<ParkSettings> parkSettingsRepository,
            IRepository<PoolWeekdaySchedule> weekdayRepository,
            IRepository<PoolScheduleException> exceptionRepository,
            TimeProvider timeProvider)
        {
            SwimSlotRepository = swimSlotRepository;
            SwimReservationRepository = swimReservationRepository;
            BookingRepository = bookingRepository;
            ParkSettingsRepository = parkSettingsRepository;
            WeekdayRepository = weekdayRepository;
            ExceptionRepository = exceptionRepository;
            TimeProvider = timeProvider;
        }

        // Days of the stay that still have a slot to choose; worked out from the rules, so nothing is stored yet.
        // A closed day from today until the day before departure is listed too, so the app can show it as closed.
        public async Task<List<SwimDayOptionResponse>> GetDaysAsync(Guid bookingId)
        {
            Booking booking = await GetBookingAsync(bookingId);
            PoolRules rules = await GetRulesAsync();
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            DateOnly parkToday = DateOnly.FromDateTime(parkNow.DateTime);

            List<SwimDayOptionResponse> days = [];
            for (DateOnly date = booking.ArrivalDate; date <= booking.DepartureDate; date = date.AddDays(1))
            {
                if (rules.GetDay(date).IsClosed)
                {
                    if (date >= parkToday && date < booking.DepartureDate)
                        days.Add(new SwimDayOptionResponse() { Date = date, IsClosed = true });
                }
                else if (rules.CreateSwimSlots(date).Any(slot => slot.IsAvailableTo(booking, parkNow)))
                {
                    days.Add(new SwimDayOptionResponse() { Date = date });
                }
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
            PoolRules rules = await GetRulesAsync();
            PoolDay poolDay = rules.GetDay(date);
            List<SwimSlot> slots = (await GetOrCreateSlotsAsync(rules, date))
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
                IsClosed = poolDay.IsClosed,
                ClosedReason = poolDay.IsClosed ? poolDay.Reason : null,
            };
        }

        private async Task<List<SwimSlot>> GetOrCreateSlotsAsync(PoolRules rules, DateOnly date)
        {
            List<SwimSlot> slots = await SwimSlotRepository.GetByDateAsync(date);
            if (slots.Count > 0)
                return slots;

            // A closed day stores nothing, so it gets its slots once it opens again.
            List<SwimSlot> newSlots = rules.CreateSwimSlots(date);
            if (newSlots.Count == 0)
                return [];

            if (await SwimSlotRepository.TryAddRangeAsync(newSlots))
                return newSlots;

            return await SwimSlotRepository.GetByDateAsync(date);
        }

        // A cancelled booking is soft-deleted and therefore not found: only active bookings may swim.
        private async Task<Booking> GetBookingAsync(Guid bookingId)
            => await BookingRepository.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException("Je boeking is niet gevonden of geannuleerd.");

        private async Task<PoolRules> GetRulesAsync()
        {
            ParkSettings settings = (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

            return PoolRules.From(settings, await WeekdayRepository.GetAllAsync(), await ExceptionRepository.GetAllAsync());
        }
    }
}
