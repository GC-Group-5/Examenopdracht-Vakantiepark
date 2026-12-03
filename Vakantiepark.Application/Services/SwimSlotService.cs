using System.Globalization;
using Microsoft.Extensions.Logging;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Settings;
using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Services
{
    // US-22: a guest with an active booking sees the swim slots during his stay and how many places are left.
    // US-23: and reserves places in a slot for (part of) his party.
    // US-25: staff see per day who is coming; a beheerder changes capacities and cancels reservations.
    // US-58: new slots follow the pool rules for that date (PoolRules); a closed day has no slots.
    public class SwimSlotService : ISwimSlotService
    {
        public const string SlotNotFoundMessage = "Dit zwemmoment bestaat niet.";
        public const string SlotFullMessage = "Er is niet genoeg plek meer in dit zwemmoment. Kies minder personen of een ander moment.";
        public const string ReservationNotFoundMessage = "Deze zwembadreservering bestaat niet of is al geannuleerd.";
        public const string BookingNumberNotFoundMessage = "Er is geen actieve boeking met dit boekingsnummer.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        private readonly ISwimSlotRepository SwimSlotRepository;
        private readonly ISwimReservationRepository SwimReservationRepository;
        private readonly IBookingRepository BookingRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly IRepository<PoolWeekdaySchedule> WeekdayRepository;
        private readonly IRepository<PoolScheduleException> ExceptionRepository;
        private readonly IEmailSender EmailSender;
        private readonly FrontendSettings FrontendSettings;
        private readonly TimeProvider TimeProvider;
        private readonly ILogger<SwimSlotService> Logger;

        public SwimSlotService(
            ISwimSlotRepository swimSlotRepository,
            ISwimReservationRepository swimReservationRepository,
            IBookingRepository bookingRepository,
            IRepository<ParkSettings> parkSettingsRepository,
            IRepository<PoolWeekdaySchedule> weekdayRepository,
            IRepository<PoolScheduleException> exceptionRepository,
            IEmailSender emailSender,
            FrontendSettings frontendSettings,
            TimeProvider timeProvider,
            ILogger<SwimSlotService> logger)
        {
            SwimSlotRepository = swimSlotRepository;
            SwimReservationRepository = swimReservationRepository;
            BookingRepository = bookingRepository;
            ParkSettingsRepository = parkSettingsRepository;
            WeekdayRepository = weekdayRepository;
            ExceptionRepository = exceptionRepository;
            EmailSender = emailSender;
            FrontendSettings = frontendSettings;
            TimeProvider = timeProvider;
            Logger = logger;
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

            await ReservePlacesAsync(booking, slot, request, parkNow);

            return await GetDayAsync(booking, slot.Date, parkNow);
        }

        // The same rules as the guest's own reservation: capacity, daily limit, during the stay and not started.
        public async Task<SwimManagementSlotResponse> ReserveForBookingNumberAsync(Guid swimSlotId, CreateStaffSwimReservationRequest request)
        {
            Booking booking = await BookingRepository.GetByBookingNumberAsync(request.BookingNumber.Trim().ToUpperInvariant())
                ?? throw new KeyNotFoundException(BookingNumberNotFoundMessage);
            SwimSlot slot = await SwimSlotRepository.GetByIdAsync(swimSlotId)
                ?? throw new KeyNotFoundException(SlotNotFoundMessage);
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            await ReservePlacesAsync(booking, slot, new CreateSwimReservationRequest() { NumberOfPeople = request.NumberOfPeople }, parkNow);

            List<SwimReservation> reservations = await SwimReservationRepository.GetBySlotIdsWithBookingAsync([slot.Id]);
            return slot.ToManagementResponse(reservations, parkNow);
        }

        private async Task ReservePlacesAsync(Booking booking, SwimSlot slot, CreateSwimReservationRequest request, DateTimeOffset parkNow)
        {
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
                throw new ArgumentException($"{CreateSwimReservationRequestValidation.DailyLimitMessage(booking.NumberOfGuests)} Kies minder personen.");
        }

        // US-24: upcoming and past apart; a cancelled reservation is gone, the places are free again.
        public async Task<MySwimReservationsResponse> GetMyReservationsAsync(Guid bookingId)
        {
            Booking booking = await GetBookingAsync(bookingId);
            ParkSettings settings = await GetSettingsAsync();
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            List<SwimReservation> reservations = await SwimReservationRepository.GetByBookingWithSlotAsync(booking.Id);
            return ToMyReservations(reservations, settings, parkNow);
        }

        // The guest cancels himself, so no email: he knows what he did.
        public async Task<MySwimReservationsResponse> CancelMyReservationAsync(Guid bookingId, Guid reservationId)
        {
            SwimReservation reservation = await FindOwnReservationAsync(bookingId, reservationId);
            ParkSettings settings = await GetSettingsAsync();
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            reservation.SwimSlot.ValidateCancel(settings, parkNow);
            await SwimReservationRepository.CancelAsync(reservation);

            List<SwimReservation> rest = await SwimReservationRepository.GetByBookingWithSlotAsync(bookingId);
            return ToMyReservations(rest, settings, parkNow);
        }

        // One step: the checks of a new reservation (stay, started, capacity, daily limit) all run again,
        // so a move is never safer than a fresh reservation would be.
        public async Task<MySwimReservationsResponse> MoveMyReservationAsync(Guid bookingId, Guid reservationId, MoveSwimReservationRequest request)
        {
            Booking booking = await GetBookingAsync(bookingId);
            SwimReservation reservation = await FindOwnReservationAsync(bookingId, reservationId);
            ParkSettings settings = await GetSettingsAsync();
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            reservation.SwimSlot.ValidateMove(settings, parkNow);

            if (request.TargetSwimSlotId is not Guid targetSlotId)
                throw new ArgumentException("Kies een ander zwemmoment.");

            if (targetSlotId == reservation.SwimSlotId)
                throw new ArgumentException("Kies een ander moment dan je huidige reservering.");

            SwimSlot target = await SwimSlotRepository.GetByIdAsync(targetSlotId)
                ?? throw new KeyNotFoundException(SlotNotFoundMessage);

            if (!target.IsAvailableTo(booking, parkNow))
                throw new ArgumentException(CreateSwimReservationRequestValidation.NotDuringStayMessage);

            SwimReservationResult result = await SwimReservationRepository.TryMoveAsync(reservation, targetSlotId, booking.NumberOfGuests);

            if (result == SwimReservationResult.SlotFull)
                throw new ArgumentException(SlotFullMessage);

            if (result == SwimReservationResult.DailyLimitReached)
                throw new ArgumentException($"{CreateSwimReservationRequestValidation.DailyLimitMessage(booking.NumberOfGuests)} Kies een andere dag.");

            List<SwimReservation> all = await SwimReservationRepository.GetByBookingWithSlotAsync(bookingId);
            return ToMyReservations(all, settings, parkNow);
        }

        // Someone else's reservation reads as "does not exist", so the screen never reveals other bookings.
        private async Task<SwimReservation> FindOwnReservationAsync(Guid bookingId, Guid reservationId)
        {
            SwimReservation reservation = await SwimReservationRepository.GetByIdWithDetailsAsync(reservationId)
                ?? throw new KeyNotFoundException(ReservationNotFoundMessage);

            if (reservation.BookingId != bookingId)
                throw new KeyNotFoundException(ReservationNotFoundMessage);

            return reservation;
        }

        private static MySwimReservationsResponse ToMyReservations(List<SwimReservation> reservations, ParkSettings settings, DateTimeOffset parkNow)
            => new MySwimReservationsResponse()
            {
                Upcoming = reservations
                    .Where(reservation => !reservation.SwimSlot.HasStarted(parkNow))
                    .Select(reservation => reservation.ToMyResponse(settings, parkNow))
                    .ToList(),
                Past = reservations
                    .Where(reservation => reservation.SwimSlot.HasStarted(parkNow))
                    .Select(reservation => reservation.ToMyResponse(settings, parkNow))
                    .ToList(),
            };

        // US-25: every slot of the day, also the ones that have started, so staff see who is in the water now.
        public async Task<List<SwimManagementSlotResponse>> GetManagementByDateAsync(DateOnly date)
        {
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            date.ValidateManagementDate(DateOnly.FromDateTime(parkNow.DateTime));

            List<SwimSlot> slots = await GetOrCreateSlotsAsync(await GetRulesAsync(), date);
            List<SwimReservation> reservations = await SwimReservationRepository.GetBySlotIdsWithBookingAsync(slots.Select(slot => slot.Id).ToList());

            return slots
                .OrderBy(slot => slot.StartTime)
                .Select(slot => slot.ToManagementResponse(reservations, parkNow))
                .ToList();
        }

        // Lowering below what is reserved is allowed (maintenance cannot wait): the guests keep their places,
        // the overview shows how many are over, and no new reservations fit until there is room again.
        public async Task<SwimManagementSlotResponse> UpdateCapacityAsync(Guid swimSlotId, ChangeSwimSlotCapacityRequest request)
        {
            SwimSlot slot = await SwimSlotRepository.GetByIdAsync(swimSlotId)
                ?? throw new KeyNotFoundException(SlotNotFoundMessage);
            DateTimeOffset parkNow = TimeProvider.GetParkNow();

            request.Validate(slot.HasStarted(parkNow));

            slot.Capacity = request.Capacity;
            slot.CapacityChangeReason = request.Reason.Trim();
            await SwimSlotRepository.UpdateAsync(slot);

            List<SwimReservation> reservations = await SwimReservationRepository.GetBySlotIdsWithBookingAsync([slot.Id]);
            return slot.ToManagementResponse(reservations, parkNow);
        }

        // The places come free at once; the guest gets an email, because he did not cancel himself.
        public async Task CancelReservationAsync(Guid reservationId)
        {
            SwimReservation reservation = await SwimReservationRepository.GetByIdWithDetailsAsync(reservationId)
                ?? throw new KeyNotFoundException(ReservationNotFoundMessage);

            await SwimReservationRepository.CancelAsync(reservation);
            await SendCancellationAsync(reservation);
        }

        // Like the booking emails: a mail server that is down is logged, the cancellation stays.
        private async Task SendCancellationAsync(SwimReservation reservation)
        {
            try
            {
                RenderedEmail email = EmailTemplate.Render(EmailTemplate.SwimReservationCancellation, new Dictionary<string, string>
                {
                    ["Name"] = reservation.Booking.Name,
                    ["Date"] = reservation.SwimSlot.Date.ToString("dddd d MMMM yyyy", Dutch),
                    ["StartTime"] = reservation.SwimSlot.StartTime.ToString("HH:mm", Dutch),
                    ["EndTime"] = reservation.SwimSlot.EndTime.ToString("HH:mm", Dutch),
                    ["NumberOfPeople"] = reservation.NumberOfPeople == 1 ? "1 persoon" : $"{reservation.NumberOfPeople} personen",
                    ["SwimUrl"] = $"{FrontendSettings.BaseUrl.TrimEnd('/')}/zwemmen",
                });

                await EmailSender.SendAsync(reservation.Booking.Email, "Je zwemmoment is geannuleerd", email.HtmlBody, email.TextBody);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Could not send the swim cancellation email for booking {BookingNumber}.", reservation.Booking.BookingNumber);
            }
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

        private async Task<ParkSettings> GetSettingsAsync()
            => (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

        private async Task<PoolRules> GetRulesAsync()
            => PoolRules.From(await GetSettingsAsync(), await WeekdayRepository.GetAllAsync(), await ExceptionRepository.GetAllAsync());
    }
}
