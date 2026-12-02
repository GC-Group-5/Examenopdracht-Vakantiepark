namespace Vakantiepark.Application.Validations.Swimming
{
    public static class SwimDateValidation
    {
        // US-25: staff look back at last year and plan up to a year ahead; slots are only stored for these days.
        public const int ManagementDaysBack = 365;
        public const int ManagementDaysAhead = 365;

        public static void ValidateManagementDate(this DateOnly date, DateOnly parkToday)
        {
            if (date < parkToday.AddDays(-ManagementDaysBack) || date > parkToday.AddDays(ManagementDaysAhead))
                throw new ArgumentException("Kies een dag binnen een jaar voor of na vandaag.");
        }

        public static void ValidateSwimDate(this DateOnly date, DateOnly arrivalDate, DateOnly departureDate, DateOnly parkToday)
        {
            if (date < arrivalDate || date > departureDate)
                throw new ArgumentException("Je kunt alleen zwemmomenten bekijken voor dagen tijdens je verblijf.");

            if (date < parkToday)
                throw new ArgumentException("Deze dag is al voorbij. Kies een andere dag.");
        }
    }
}
