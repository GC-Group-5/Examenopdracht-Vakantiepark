using System.Globalization;
using Microsoft.Extensions.Logging;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Settings;
using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Services
{
    // US-58: new rules only shape days that have no swim slots yet. When a rule closes a day or shortens it,
    // the stored slots that no longer fit are removed, and so are the reservations in them, after confirmation.
    public class PoolScheduleService : IPoolScheduleService
    {
        public const string NotFoundMessage = "Deze afwijking bestaat niet.";
        public const string TimesChangedReason = "De openingstijden van het zwembad zijn gewijzigd.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        // Monday first, as on the settings page.
        private static readonly DayOfWeek[] Week =
        [
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
        ];

        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly IRepository<PoolWeekdaySchedule> WeekdayRepository;
        private readonly IRepository<PoolScheduleException> ExceptionRepository;
        private readonly ISwimSlotRepository SwimSlotRepository;
        private readonly ISwimReservationRepository SwimReservationRepository;
        private readonly IEmailSender EmailSender;
        private readonly FrontendSettings FrontendSettings;
        private readonly TimeProvider TimeProvider;
        private readonly ILogger<PoolScheduleService> Logger;

        public PoolScheduleService(
            IRepository<ParkSettings> parkSettingsRepository,
            IRepository<PoolWeekdaySchedule> weekdayRepository,
            IRepository<PoolScheduleException> exceptionRepository,
            ISwimSlotRepository swimSlotRepository,
            ISwimReservationRepository swimReservationRepository,
            IEmailSender emailSender,
            FrontendSettings frontendSettings,
            TimeProvider timeProvider,
            ILogger<PoolScheduleService> logger)
        {
            ParkSettingsRepository = parkSettingsRepository;
            WeekdayRepository = weekdayRepository;
            ExceptionRepository = exceptionRepository;
            SwimSlotRepository = swimSlotRepository;
            SwimReservationRepository = swimReservationRepository;
            EmailSender = emailSender;
            FrontendSettings = frontendSettings;
            TimeProvider = timeProvider;
            Logger = logger;
        }

        public async Task<PoolSettingsResponse> GetAsync()
        {
            ParkSettings settings = await GetSettingsAsync();
            List<PoolWeekdaySchedule> weekdays = (await WeekdayRepository.GetAllAsync()).ToList();
            DateOnly parkToday = GetParkToday();

            return new PoolSettingsResponse()
            {
                Standard = settings.ToPoolStandardRequest(),
                Weekdays = Week
                    .Select(day => weekdays.FirstOrDefault(weekday => weekday.Day == day).ToRequest(day))
                    .ToList(),
                Exceptions = (await ExceptionRepository.GetAllAsync())
                    .Where(exception => exception.EndDate >= parkToday)
                    .OrderBy(exception => exception.StartDate)
                    .Select(exception => exception.ToResponse())
                    .ToList(),
            };
        }

        public async Task<PoolChangeResponse> UpdateStandardAsync(SavePoolStandardRequest request)
        {
            ParkSettings settings = await GetSettingsAsync();
            List<PoolWeekdaySchedule> weekdays = (await WeekdayRepository.GetAllAsync()).ToList();
            List<PoolScheduleException> exceptions = (await ExceptionRepository.GetAllAsync()).ToList();

            // Filled in: [Required] on the request is checked before the service is called.
            TimeOnly opensAt = request.OpensAt!.Value;
            TimeOnly closesAt = request.ClosesAt!.Value;
            int slotMinutes = request.SlotMinutes!.Value;
            int capacity = request.Capacity!.Value;

            PoolRules rules = new PoolRules(opensAt, closesAt, slotMinutes, capacity, weekdays, exceptions);
            rules.WithoutExceptions().ValidateWeek(GetParkToday());

            return await ApplyAsync(rules, request.ConfirmAffectedReservations, TimesChangedReason, async () =>
            {
                settings.PoolOpensAt = opensAt;
                settings.PoolClosesAt = closesAt;
                settings.SwimSlotMinutes = slotMinutes;
                settings.SwimSlotDefaultCapacity = capacity;
                await ParkSettingsRepository.UpdateAsync(settings);
            });
        }

        public async Task<PoolChangeResponse> UpdateWeekdaysAsync(SavePoolWeekdaysRequest request)
        {
            request.Validate();
            ParkSettings settings = await GetSettingsAsync();
            List<PoolWeekdaySchedule> existing = (await WeekdayRepository.GetAllAsync()).ToList();
            List<PoolScheduleException> exceptions = (await ExceptionRepository.GetAllAsync()).ToList();

            List<PoolWeekdaySchedule> newWeekdays = request.Weekdays
                .Where(weekday => !weekday.FollowsStandard())
                .Select(weekday =>
                {
                    PoolWeekdaySchedule schedule = new PoolWeekdaySchedule();
                    schedule.Apply(weekday);
                    return schedule;
                })
                .ToList();
            PoolRules rules = PoolRules.From(settings, newWeekdays, exceptions);
            rules.WithoutExceptions().ValidateWeek(GetParkToday());

            return await ApplyAsync(rules, request.ConfirmAffectedReservations, TimesChangedReason, async () =>
            {
                foreach (SavePoolWeekdayRequest weekday in request.Weekdays)
                    await SaveWeekdayAsync(existing.FirstOrDefault(schedule => schedule.Day == weekday.Day), weekday);
            });
        }

        public async Task<PoolChangeResponse> AddExceptionAsync(SavePoolExceptionRequest request)
        {
            ParkSettings settings = await GetSettingsAsync();
            List<PoolWeekdaySchedule> weekdays = (await WeekdayRepository.GetAllAsync()).ToList();
            List<PoolScheduleException> exceptions = (await ExceptionRepository.GetAllAsync()).ToList();
            request.Validate(exceptions, GetParkToday());

            PoolScheduleException exception = request.ToEntity();
            PoolRules rules = PoolRules.From(settings, weekdays, exceptions.Append(exception));
            for (DateOnly date = exception.StartDate; date <= exception.EndDate; date = date.AddDays(1))
                rules.GetDay(date).ValidateOpenHours(rules.SlotMinutes, date.ToString("dd-MM-yyyy", Dutch));

            return await ApplyAsync(rules, request.ConfirmAffectedReservations, exception.Reason, async () =>
                await ExceptionRepository.AddAsync(exception));
        }

        // Ending an exception early can also shorten days again, so it follows the same confirmation.
        public async Task<PoolChangeResponse> DeleteExceptionAsync(Guid id, bool confirmAffectedReservations)
        {
            PoolScheduleException exception = await ExceptionRepository.GetByIdAsync(id)
                ?? throw new KeyNotFoundException(NotFoundMessage);
            ParkSettings settings = await GetSettingsAsync();
            List<PoolWeekdaySchedule> weekdays = (await WeekdayRepository.GetAllAsync()).ToList();
            List<PoolScheduleException> others = (await ExceptionRepository.GetAllAsync())
                .Where(other => other.Id != id)
                .ToList();

            PoolRules rules = PoolRules.From(settings, weekdays, others);
            return await ApplyAsync(rules, confirmAffectedReservations, TimesChangedReason, async () =>
                await ExceptionRepository.DeleteAsync(exception));
        }

        // Slots that already started today are history and stay as they are.
        private async Task<PoolChangeResponse> ApplyAsync(PoolRules rules, bool confirmed, string reason, Func<Task> save)
        {
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            DateOnly parkToday = DateOnly.FromDateTime(parkNow.DateTime);
            TimeOnly parkTime = TimeOnly.FromDateTime(parkNow.DateTime);

            List<SwimSlot> slotsToRemove = (await SwimSlotRepository.GetFromDateAsync(parkToday))
                .Where(slot => slot.Date > parkToday || slot.StartTime > parkTime)
                .Where(slot => !rules.Keeps(slot))
                .ToList();
            List<SwimReservation> reservations = slotsToRemove.Count == 0
                ? []
                : await SwimReservationRepository.GetActiveBySlotIdsAsync(slotsToRemove.Select(slot => slot.Id).ToList());

            if (reservations.Count > 0 && !confirmed)
            {
                return new PoolChangeResponse()
                {
                    RequiresConfirmation = true,
                    Message = $"Door deze wijziging vervallen {reservations.Count} zwemreservering(en). Bevestig om op te slaan; de gasten krijgen dan een e-mail.",
                    AffectedReservations = reservations.Select(reservation => reservation.ToAffectedResponse()).ToList(),
                };
            }

            await save();
            if (slotsToRemove.Count > 0)
                await SwimSlotRepository.RemoveWithReservationsAsync(slotsToRemove, reservations);

            foreach (SwimReservation reservation in reservations)
                await SendCancellationAsync(reservation, reason);

            return new PoolChangeResponse()
            {
                Saved = true,
                Message = reservations.Count == 0
                    ? "De zwembadinstellingen zijn opgeslagen."
                    : $"De zwembadinstellingen zijn opgeslagen. {reservations.Count} zwemreservering(en) zijn geannuleerd en de gasten zijn gemaild.",
                CancelledReservations = reservations.Count,
            };
        }

        private async Task SaveWeekdayAsync(PoolWeekdaySchedule? existing, SavePoolWeekdayRequest request)
        {
            if (request.FollowsStandard())
            {
                if (existing is not null)
                    await WeekdayRepository.DeleteAsync(existing);

                return;
            }

            if (existing is null)
            {
                PoolWeekdaySchedule schedule = new PoolWeekdaySchedule();
                schedule.Apply(request);
                await WeekdayRepository.AddAsync(schedule);
                return;
            }

            existing.Apply(request);
            await WeekdayRepository.UpdateAsync(existing);
        }

        // A failed email is logged; the change itself is already saved.
        private async Task SendCancellationAsync(SwimReservation reservation, string reason)
        {
            try
            {
                RenderedEmail email = EmailTemplate.Render(EmailTemplate.SwimReservationCancelled, new Dictionary<string, string>
                {
                    ["Name"] = reservation.Booking.Name,
                    ["BookingNumber"] = reservation.Booking.BookingNumber,
                    ["Date"] = reservation.SwimSlot.Date.ToString("dddd d MMMM yyyy", Dutch),
                    ["Time"] = $"{reservation.SwimSlot.StartTime.ToString("HH:mm", Dutch)} – {reservation.SwimSlot.EndTime.ToString("HH:mm", Dutch)}",
                    ["NumberOfPeople"] = reservation.NumberOfPeople == 1 ? "1 persoon" : $"{reservation.NumberOfPeople} personen",
                    ["Reason"] = reason,
                    ["SwimUrl"] = $"{FrontendSettings.BaseUrl.TrimEnd('/')}/zwemmen",
                });

                await EmailSender.SendAsync(reservation.Booking.Email, "Je zwemmoment is geannuleerd", email.HtmlBody, email.TextBody);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Could not send the swim cancellation email for booking {BookingNumber}.", reservation.Booking.BookingNumber);
            }
        }

        private DateOnly GetParkToday()
            => DateOnly.FromDateTime(TimeProvider.GetParkNow().DateTime);

        private async Task<ParkSettings> GetSettingsAsync()
            => (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");
    }
}
