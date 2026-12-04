using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Accommodation;

namespace Vakantiepark.UI.Application.Interfaces
{
    // US-31: the beheerder manages the zones and which accommodation lies in which zone.
    public interface IZoneService
    {
        Task<ApiResponse<List<ZoneResponse>>> GetAllAsync();
        Task<ApiResponse<ZoneResponse>> CreateAsync(SaveZoneRequest request);
        Task<ApiResponse<ZoneResponse>> UpdateAsync(Guid id, SaveZoneRequest request);
        Task<ApiResponse<object?>> DeleteAsync(Guid id);
        Task<ApiResponse<object?>> LinkAccommodationAsync(Guid zoneId, string accommodationCode);
    }
}
