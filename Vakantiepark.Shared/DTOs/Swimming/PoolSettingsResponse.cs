namespace Vakantiepark.Shared.DTOs.Swimming
{
    // US-58: everything on the pool tab of the settings page; weekdays always Monday to Sunday.
    public class PoolSettingsResponse
    {
        public SavePoolStandardRequest Standard { get; set; } = new();
        public List<SavePoolWeekdayRequest> Weekdays { get; set; } = [];

        // Only exceptions that have not ended yet.
        public List<PoolExceptionResponse> Exceptions { get; set; } = [];
    }
}
