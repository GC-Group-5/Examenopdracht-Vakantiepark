using System.Globalization;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Validations.Swimming
{
    // US-58: the rules for the pool's standard day, weekday rules and exceptions.
    public static class PoolScheduleValidation
    {
        public const string WeekdaysMessage = "Geef voor elke dag van de week precies één regel op.";
        public const string EndBeforeStartMessage = "De einddatum moet op of na de begindatum liggen.";
        public const string StartInPastMessage = "Een afwijking kan niet in het verleden beginnen.";
        public const string OverlapMessage = "Deze periode overlapt een andere afwijking. Pas die aan of verwijder hem eerst.";
        public const string NothingDifferentMessage = "Kies andere tijden, een andere capaciteit of 'gesloten'.";

        private const int DaysInWeek = 7;
        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        public static void Validate(this SavePoolWeekdaysRequest request)
        {
            if (request.Weekdays.Count != DaysInWeek || request.Weekdays.Select(weekday => weekday.Day).Distinct().Count() != DaysInWeek)
                throw new ArgumentException(WeekdaysMessage);
        }

        public static void Validate(this SavePoolExceptionRequest request, IEnumerable<PoolScheduleException> existing, DateOnly parkToday)
        {
            DateOnly startDate = request.StartDate!.Value;
            DateOnly endDate = request.EndDate!.Value;

            if (endDate < startDate)
                throw new ArgumentException(EndBeforeStartMessage);

            if (startDate < parkToday)
                throw new ArgumentException(StartInPastMessage);

            // One exception per date keeps it clear which rule decides a day.
            if (existing.Any(other => other.StartDate <= endDate && startDate <= other.EndDate))
                throw new ArgumentException(OverlapMessage);

            if (!request.IsClosed && request.OpensAt is null && request.ClosesAt is null && request.Capacity is null)
                throw new ArgumentException(NothingDifferentMessage);
        }

        // Every open day in the next week must hold at least one whole swim block.
        public static void ValidateWeek(this PoolRules rules, DateOnly parkToday)
        {
            for (int offset = 0; offset < DaysInWeek; offset++)
            {
                DateOnly date = parkToday.AddDays(offset);
                rules.GetDay(date).ValidateOpenHours(rules.SlotMinutes, date.ToString("dddd", Dutch));
            }
        }

        // whenText names the day in the message, e.g. "maandag" or "21-12-2026".
        public static void ValidateOpenHours(this PoolDay day, int slotMinutes, string whenText)
        {
            if (day.IsClosed)
                return;

            if (day.ClosesAt <= day.OpensAt)
                throw new ArgumentException($"Op {whenText} moet de sluitingstijd na de openingstijd liggen.");

            if ((day.ClosesAt - day.OpensAt).TotalMinutes < slotMinutes)
                throw new ArgumentException($"Op {whenText} past tussen openen en sluiten geen heel zwemblok van {slotMinutes} minuten.");
        }
    }
}
