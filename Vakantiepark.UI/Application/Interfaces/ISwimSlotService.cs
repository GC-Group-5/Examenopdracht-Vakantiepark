using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.UI.Application.Interfaces
{
    // Swim slots for a guest logged in with his booking (US-22), and reserving one (US-23).
    public interface ISwimSlotService
    {
        Task<ApiResponse<List<SwimDayOptionResponse>>> GetDaysAsync();
        Task<ApiResponse<SwimDayResponse>> GetByDateAsync(DateOnly date);
        Task<ApiResponse<SwimDayResponse>> ReserveAsync(Guid swimSlotId, CreateSwimReservationRequest request);

        // US-24: the guest's own swim reservations, with cancel and move.
        Task<ApiResponse<MySwimReservationsResponse>> GetMyReservationsAsync();
        Task<ApiResponse<MySwimReservationsResponse>> CancelMyReservationAsync(Guid reservationId);
        Task<ApiResponse<MySwimReservationsResponse>> MoveMyReservationAsync(Guid reservationId, MoveSwimReservationRequest request);

        // US-25: zwembadbeheer.
        Task<ApiResponse<List<SwimManagementSlotResponse>>> GetManagementByDateAsync(DateOnly date);
        Task<ApiResponse<SwimManagementSlotResponse>> UpdateCapacityAsync(Guid swimSlotId, ChangeSwimSlotCapacityRequest request);
        Task<ApiResponse<object>> CancelReservationAsync(Guid reservationId);
        Task<ApiResponse<SwimManagementSlotResponse>> ReserveForBookingNumberAsync(Guid swimSlotId, CreateStaffSwimReservationRequest request);
    }
}
