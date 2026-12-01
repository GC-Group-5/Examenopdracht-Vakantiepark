namespace Vakantiepark.Shared.DTOs.Cleaning
{
    // US-32: one finished cleaning in the history: which unit, who cleaned it and when.
    public class CleaningHistoryItemResponse
    {
        public string UnitCode { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public string Zone { get; set; } = string.Empty;
        public string CleanedBy { get; set; } = string.Empty;
        public DateTime FinishedAt { get; set; }
    }
}
