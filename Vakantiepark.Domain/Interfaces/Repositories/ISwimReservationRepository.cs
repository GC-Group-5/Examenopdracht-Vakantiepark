using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface ISwimReservationRepository : IRepository<SwimReservation>
    {
        // Reserved places per slot; a slot without reservations is left out.
        Task<Dictionary<Guid, int>> GetReservedPlacesBySlotAsync(List<Guid> swimSlotIds);

        Task<int> GetReservedPlacesForBookingOnAsync(Guid bookingId, DateOnly date);

        // US-23: checks the slot capacity and the booking's daily limit and saves in one go, so two requests
        // at the same moment can never together go over either limit.
        Task<SwimReservationResult> TryReserveAsync(SwimReservation reservation, int maxPlacesPerDay);
    }
}
