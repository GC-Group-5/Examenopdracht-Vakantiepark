using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface ISwimSlotRepository : IRepository<SwimSlot>
    {
        Task<List<SwimSlot>> GetByDateAsync(DateOnly date);

        // False when another request stored slots for the same day first.
        Task<bool> TryAddRangeAsync(List<SwimSlot> slots);

        // US-58: every stored slot on or after this date, to see which ones a new pool rule closes.
        Task<List<SwimSlot>> GetFromDateAsync(DateOnly date);

        // US-58: removes the slots and the reservations in them together, so no reservation is left without its slot.
        Task RemoveWithReservationsAsync(List<SwimSlot> slots, List<SwimReservation> reservations);
    }
}
