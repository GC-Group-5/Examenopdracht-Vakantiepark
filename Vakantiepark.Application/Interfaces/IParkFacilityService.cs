using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.Application.Interfaces
{
    public interface IParkFacilityService
    {
        Task<List<ParkFacilityResponse>> GetAllAsync();
        Task<string> GetFaultPhoneNumberAsync();

        // US-28: staff keep the park information; activities are not managed here.
        Task<ParkFacilityResponse> CreateAsync(ParkFacilityUpsertRequest request);
        Task<ParkFacilityResponse> UpdateAsync(Guid id, ParkFacilityUpsertRequest request);
        Task DeleteAsync(Guid id);
    }
}
