using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Application.Helpers
{
    // How long a stay may be: a minimum in the high season (US-06) and a maximum (US-52).
    // The search shows the message instead of results; quote, create and change reject the stay with it.
    public static class StayLengthRule
    {
        public static string? GetMessage(IEnumerable<Season> seasons, ParkSettings settings, DateOnly arrivalDate, DateOnly departureDate)
        {
            int nights = departureDate.DayNumber - arrivalDate.DayNumber;
            Season? highSeason = seasons
                .Where(season => season.IsHighSeason)
                .FirstOrDefault(season => season.StartDate < departureDate && arrivalDate <= season.EndDate);

            if (highSeason is null)
                return nights > settings.MaximumNights ? $"Een verblijf mag maximaal {settings.MaximumNights} nachten duren." : null;

            if (nights < settings.HighSeasonMinimumNights)
                return $"In het hoogseizoen ({highSeason.Name}) moet een boeking minimaal {settings.HighSeasonMinimumNights} nachten zijn.";

            if (nights > settings.HighSeasonMaximumNights)
                return $"In het hoogseizoen ({highSeason.Name}) mag een boeking maximaal {settings.HighSeasonMaximumNights} nachten zijn.";

            return null;
        }
    }
}
