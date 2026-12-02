using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface ISwimReservationRepository : IRepository<SwimReservation>
    {
        // Reserved places per slot; a slot without reservations is left out.
        Task<Dictionary<Guid, int>> GetReservedPlacesBySlotAsync(List<Guid> swimSlotIds);

        Task<int> GetReservedPlacesForBookingOnAsync(Guid bookingId, DateOnly date);

        // US-58: the reservations in these slots, with their slot and booking for the list and the email.
        Task<List<SwimReservation>> GetActiveBySlotIdsAsync(List<Guid> swimSlotIds);

        // US-25: the reservations of these slots with their booking, for the staff overview.
        Task<List<SwimReservation>> GetBySlotIdsWithBookingAsync(List<Guid> swimSlotIds);

        // US-25: with its booking and slot, for the email to the guest after a beheerder cancels it.
        Task<SwimReservation?> GetByIdWithDetailsAsync(Guid id);

        Task CancelAsync(SwimReservation reservation);

        // US-23: checks the slot capacity and the booking's daily limit and saves in one go, so two requests
        // at the same moment can never together go over either limit.
        Task<SwimReservationResult> TryReserveAsync(SwimReservation reservation, int maxPlacesPerDay);
    }
}
