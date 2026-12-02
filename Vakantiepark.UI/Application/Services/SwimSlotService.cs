using System.Globalization;
using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Swimming;
using Vakantiepark.UI.Application.Interfaces;

namespace Vakantiepark.UI.Application.Services
{
    public class SwimSlotService : ISwimSlotService
    {
        private readonly IHttpService HttpService;

        public SwimSlotService(IHttpService httpService)
        {
            HttpService = httpService;
        }

        public async Task<ApiResponse<List<SwimDayOptionResponse>>> GetDaysAsync()
            => await HttpService.GetAsync<List<SwimDayOptionResponse>>("/SwimSlot/Days");

        public async Task<ApiResponse<SwimDayResponse>> GetByDateAsync(DateOnly date)
            => await HttpService.GetAsync<SwimDayResponse>($"/SwimSlot?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        public async Task<ApiResponse<SwimDayResponse>> ReserveAsync(Guid swimSlotId, CreateSwimReservationRequest request)
            => await HttpService.PostAsync<SwimDayResponse, CreateSwimReservationRequest>($"/SwimSlot/{swimSlotId}/Reservations", request);

        public async Task<ApiResponse<List<SwimManagementSlotResponse>>> GetManagementByDateAsync(DateOnly date)
            => await HttpService.GetAsync<List<SwimManagementSlotResponse>>($"/SwimManagement?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        public async Task<ApiResponse<SwimManagementSlotResponse>> UpdateCapacityAsync(Guid swimSlotId, ChangeSwimSlotCapacityRequest request)
            => await HttpService.PutAsync<SwimManagementSlotResponse, ChangeSwimSlotCapacityRequest>($"/SwimManagement/{swimSlotId}/Capacity", request);

        public async Task<ApiResponse<object>> CancelReservationAsync(Guid reservationId)
            => await HttpService.DeleteAsync<object>($"/SwimManagement/Reservations/{reservationId}");
    }
}
