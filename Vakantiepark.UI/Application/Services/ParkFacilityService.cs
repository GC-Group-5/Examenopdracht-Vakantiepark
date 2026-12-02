using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Park;
using Vakantiepark.UI.Application.Interfaces;

namespace Vakantiepark.UI.Application.Services
{
    public class ParkFacilityService : IParkFacilityService
    {
        private readonly IHttpService HttpService;

        public ParkFacilityService(IHttpService httpService)
        {
            HttpService = httpService;
        }

        public async Task<ApiResponse<List<ParkFacilityResponse>>> GetAllAsync()
            => await HttpService.GetAsync<List<ParkFacilityResponse>>("/ParkFacility");

        // US-28: the staff screen adds, changes and removes park information.
        public async Task<ApiResponse<ParkFacilityResponse>> CreateAsync(ParkFacilityUpsertRequest request)
            => await HttpService.PostAsync<ParkFacilityResponse, ParkFacilityUpsertRequest>("/ParkFacility", request);

        public async Task<ApiResponse<ParkFacilityResponse>> UpdateAsync(Guid id, ParkFacilityUpsertRequest request)
            => await HttpService.PutAsync<ParkFacilityResponse, ParkFacilityUpsertRequest>($"/ParkFacility/{id}", request);

        public async Task<ApiResponse<object?>> DeleteAsync(Guid id)
            => await HttpService.DeleteAsync<object?>($"/ParkFacility/{id}");
    }
}
