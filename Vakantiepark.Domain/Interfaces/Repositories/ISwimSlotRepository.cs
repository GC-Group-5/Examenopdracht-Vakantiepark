using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface ISwimSlotRepository : IRepository<SwimSlot>
    {
        Task<List<SwimSlot>> GetByDateAsync(DateOnly date);
        Task<List<SwimSlot>> GetByDateWithReservationsAsync(DateOnly date);
        Task<SwimReservation?> GetReservationWithDetailsAsync(Guid reservationId);
        Task<int?> UpdateCapacityAsync(Guid slotId, int capacity, string reason);
        Task<SwimReservationAttempt> TryAddReservationAsync(SwimReservation reservation);

        // False when another request stored slots for the same day first.
        Task<bool> TryAddRangeAsync(List<SwimSlot> slots);
    }

    public enum SwimReservationAttempt
    {
        Created,
        CapacityReached,
        DailyLimitReached,
        AlreadyReserved,
        SlotNotFound,
        BookingNotFound,
    }
}
