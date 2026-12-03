namespace Vakantiepark.Application.Interfaces
{
    // US-26: realistic bookings for the demo and for testing by hand. Program.cs only calls it in Development.
    public interface IDemoDataService
    {
        Task SeedAsync();
    }
}
