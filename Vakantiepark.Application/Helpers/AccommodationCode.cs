namespace Vakantiepark.Application.Helpers
{
    // How a typed accommodation code is read, and the message when it does not exist; shared by every service that looks one up.
    public static class AccommodationCode
    {
        public static string Normalize(string code) => code.Trim().ToUpperInvariant();

        public static string NotFoundMessage(string code) => $"Accommodatie '{code}' bestaat niet.";
    }
}
