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
    }
}
