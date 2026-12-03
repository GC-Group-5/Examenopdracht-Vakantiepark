using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.UI.Application.Interfaces
{
    // Park information for guests in the PWA (US-20).
    public interface IParkFacilityService
    {
        Task<ApiResponse<List<ParkFacilityResponse>>> GetAllAsync();
        Task<ApiResponse<string>> GetFaultPhoneNumberAsync();
        Task<ApiResponse<ParkFacilityResponse>> CreateAsync(ParkFacilityUpsertRequest request);
        Task<ApiResponse<ParkFacilityResponse>> UpdateAsync(Guid id, ParkFacilityUpsertRequest request);
        Task<ApiResponse<object?>> DeleteAsync(Guid id);
    }
}
