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

        public async Task<ApiResponse<List<DateOnly>>> GetDaysAsync()
            => await HttpService.GetAsync<List<DateOnly>>("/SwimSlot/Days");

        public async Task<ApiResponse<List<SwimSlotResponse>>> GetByDateAsync(DateOnly date)
            => await HttpService.GetAsync<List<SwimSlotResponse>>($"/SwimSlot?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        public async Task<ApiResponse<object>> ReserveAsync(Guid slotId, CreateSwimReservationRequest request)
            => await HttpService.PostAsync<object, CreateSwimReservationRequest>($"/SwimSlot/{slotId}/Reservation", request);

        public async Task<ApiResponse<object>> CancelMyReservationAsync(Guid reservationId)
            => await HttpService.DeleteAsync<object>($"/SwimSlot/Reservation/{reservationId}");

        public async Task<ApiResponse<List<SwimManagementSlotResponse>>> GetManagementByDateAsync(DateOnly date)
            => await HttpService.GetAsync<List<SwimManagementSlotResponse>>($"/SwimManagement?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");

        public async Task<ApiResponse<SwimManagementSlotResponse>> UpdateCapacityAsync(Guid slotId, ChangeSwimSlotCapacityRequest request)
            => await HttpService.PutAsync<SwimManagementSlotResponse, ChangeSwimSlotCapacityRequest>($"/SwimManagement/{slotId}/Capacity", request);

        public async Task<ApiResponse<object>> CancelReservationAsync(Guid reservationId)
            => await HttpService.DeleteAsync<object>($"/SwimManagement/{reservationId}/Reservation");
    }
}
