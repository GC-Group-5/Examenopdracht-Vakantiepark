using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.UI.Application.Interfaces
{
    // Swim slots for a guest logged in with his booking (US-22).
    public interface ISwimSlotService
    {
        Task<ApiResponse<List<DateOnly>>> GetDaysAsync();
        Task<ApiResponse<List<SwimSlotResponse>>> GetByDateAsync(DateOnly date);
        Task<ApiResponse<object>> ReserveAsync(Guid slotId, CreateSwimReservationRequest request);
        Task<ApiResponse<object>> CancelMyReservationAsync(Guid reservationId);
        Task<ApiResponse<List<SwimManagementSlotResponse>>> GetManagementByDateAsync(DateOnly date);
        Task<ApiResponse<SwimManagementSlotResponse>> UpdateCapacityAsync(Guid slotId, ChangeSwimSlotCapacityRequest request);
        Task<ApiResponse<object>> CancelReservationAsync(Guid reservationId);
    }
}
