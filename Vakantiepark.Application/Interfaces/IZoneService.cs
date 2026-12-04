using Vakantiepark.Shared.DTOs.Accommodation;

namespace Vakantiepark.Application.Interfaces
{
    // US-31: the beheerder adds, renames and removes zones and links accommodations to them.
    public interface IZoneService
    {
        Task<List<ZoneResponse>> GetAllAsync();
        Task<ZoneResponse> CreateAsync(SaveZoneRequest request);
        Task<ZoneResponse> UpdateAsync(Guid id, SaveZoneRequest request);
        Task DeleteAsync(Guid id);
        Task LinkAccommodationAsync(Guid zoneId, string accommodationCode);
    }
}
