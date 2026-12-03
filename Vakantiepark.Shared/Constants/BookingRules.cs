namespace Vakantiepark.Shared.Constants
{
    // Rules the frontend checks right away and the API checks again.
    public static class BookingRules
    {
        public const int MinimumMainBookerAge = 18;

        // From this age a person pays tourist tax (US-38).
        public const int TouristTaxMinimumAge = 12;

        // Upper bound for ?huisdieren= in a link; the real maximum comes from the accommodation.
        public const int MaxPetsInUrl = 10;

        // US-66: the booking form and the API give the same message for a party that does not fit.
        public const string MinimumGuestsMessage = "Kies minimaal 1 persoon.";
        public const string MinimumPetsMessage = "Kies minimaal 1 huisdier, of zet het vinkje uit.";

        public static string MaximumGuestsMessage(int maximumNumberOfGuests)
            => $"Er passen maximaal {maximumNumberOfGuests} {(maximumNumberOfGuests == 1 ? "persoon" : "personen")} in dit verblijf.";

        public static string MaximumPetsMessage(int maximumNumberOfPets)
            => $"In dit verblijf mogen maximaal {maximumNumberOfPets} {(maximumNumberOfPets == 1 ? "huisdier" : "huisdieren")} mee.";
    }
}