using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Accommodation;
using Vakantiepark.UI.Application.Interfaces;

namespace Vakantiepark.UI.Application.Services
{
    public class ZoneService : IZoneService
    {
        private readonly IHttpService HttpService;

        public ZoneService(IHttpService httpService)
        {
            HttpService = httpService;
        }

        public async Task<ApiResponse<List<ZoneResponse>>> GetAllAsync()
            => await HttpService.GetAsync<List<ZoneResponse>>("/Zone");

        public async Task<ApiResponse<ZoneResponse>> CreateAsync(SaveZoneRequest request)
            => await HttpService.PostAsync<ZoneResponse, SaveZoneRequest>("/Zone", request);

        public async Task<ApiResponse<ZoneResponse>> UpdateAsync(Guid id, SaveZoneRequest request)
            => await HttpService.PutAsync<ZoneResponse, SaveZoneRequest>($"/Zone/{id}", request);

        public async Task<ApiResponse<object?>> DeleteAsync(Guid id)
            => await HttpService.DeleteAsync<object?>($"/Zone/{id}");

        // The zone and the code are in the address; there is nothing to send along.
        public async Task<ApiResponse<object?>> LinkAccommodationAsync(Guid zoneId, string accommodationCode)
            => await HttpService.PutAsync<object?, object?>($"/Zone/{zoneId}/Accommodation/{Uri.EscapeDataString(accommodationCode)}", null);
    }
}
