using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Interfaces
{
    public interface ISwimSlotService
    {
        Task<List<SwimDayOptionResponse>> GetDaysAsync(Guid bookingId);
        Task<SwimDayResponse> GetByDateAsync(Guid bookingId, DateOnly date);

        // US-23: returns the day again, so the guest sees the new free places straight away.
        Task<SwimDayResponse> ReserveAsync(Guid bookingId, Guid swimSlotId, CreateSwimReservationRequest request);

        // US-25: the staff overview and the actions of a beheerder.
        Task<List<SwimManagementSlotResponse>> GetManagementByDateAsync(DateOnly date);
        Task<SwimManagementSlotResponse> UpdateCapacityAsync(Guid swimSlotId, ChangeSwimSlotCapacityRequest request);
        Task CancelReservationAsync(Guid reservationId);
    }
}
