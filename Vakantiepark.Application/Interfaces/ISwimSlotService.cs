using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Interfaces
{
    public interface ISwimSlotService
    {
        Task<List<SwimDayOptionResponse>> GetDaysAsync(Guid bookingId);
        Task<SwimDayResponse> GetByDateAsync(Guid bookingId, DateOnly date);

        // US-23: returns the day again, so the guest sees the new free places straight away.
        Task<SwimDayResponse> ReserveAsync(Guid bookingId, Guid swimSlotId, CreateSwimReservationRequest request);

        // US-24: the guest's own reservations (upcoming and past apart), cancelling one, and moving
        // one to another moment in a single step.
        Task<MySwimReservationsResponse> GetMyReservationsAsync(Guid bookingId);
        Task<MySwimReservationsResponse> CancelMyReservationAsync(Guid bookingId, Guid reservationId);
        Task<MySwimReservationsResponse> MoveMyReservationAsync(Guid bookingId, Guid reservationId, MoveSwimReservationRequest request);

        // US-25: the staff overview and the actions of a beheerder.
        Task<List<SwimManagementSlotResponse>> GetManagementByDateAsync(DateOnly date);
        Task<SwimManagementSlotResponse> UpdateCapacityAsync(Guid swimSlotId, ChangeSwimSlotCapacityRequest request);
        Task CancelReservationAsync(Guid reservationId);

        // US-23/US-33: the reception reserves for a guest who calls; returns the slot as staff see it now.
        Task<SwimManagementSlotResponse> ReserveForBookingNumberAsync(Guid swimSlotId, CreateStaffSwimReservationRequest request);
    }
}
