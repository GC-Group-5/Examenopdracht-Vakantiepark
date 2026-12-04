using Vakantiepark.Domain.Enums;

namespace Vakantiepark.Application.Validations.AccommodationSearch
{
    public static class AccommodationSearchValidation
    {
        public static void ValidateSearchPeriod(this DateOnly arrivalDate, DateOnly departureDate, int numberOfGuests, int numberOfPets, DateOnly today)
        {
            if (numberOfGuests < 1)
                throw new ArgumentException("Kies minimaal één persoon.");

            if (numberOfPets < 0)
                throw new ArgumentException("Het aantal huisdieren kan niet negatief zijn.");

            if (arrivalDate < today)
                throw new ArgumentException("De aankomstdatum ligt in het verleden. Kies een latere aankomstdatum.");

            if (departureDate <= arrivalDate)
                throw new ArgumentException("De vertrekdatum moet na de aankomstdatum liggen.");
        }

        public const string CategoryMessage = "Kies vakantiewoning of kampeerplaats als soort verblijf.";

        // Optional filter on holiday homes or camping pitches; empty means both.
        public static AccommodationCategory? ParseCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category))
                return null;

            if (Enum.TryParse(category, true, out AccommodationCategory parsed) && Enum.IsDefined(parsed))
                return parsed;

            throw new ArgumentException(CategoryMessage);
        }
    }
}
