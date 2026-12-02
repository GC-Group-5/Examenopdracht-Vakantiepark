namespace Vakantiepark.Domain.Enums
{
    // US-23: the outcome of reserving, decided while the booking and the slot are locked.
    public enum SwimReservationResult
    {
        Reserved,
        SlotFull,
        DailyLimitReached,
        // US-24: moving to another slot succeeded.
        Moved,
    }
}
