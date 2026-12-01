namespace Vakantiepark.Domain.Enums
{
    // Stored on the booking as text (US-46), so the order of the values does not matter.
    // Cancelled also sets DeletedAt, so the overlap check keeps working.
    public enum BookingState
    {
        AwaitingDeposit,
        Confirmed,
        CheckedIn,
        CheckedOut,
        Cancelled,
    }
}
