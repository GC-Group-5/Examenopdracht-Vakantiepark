namespace Vakantiepark.UI.Application.DTOs
{
    // US-21: data kept on the phone for offline use, with the moment it was last loaded.
    public class SavedValue<T>
    {
        public T Value { get; set; } = default!;
        public DateTime SavedAt { get; set; }
    }
}
