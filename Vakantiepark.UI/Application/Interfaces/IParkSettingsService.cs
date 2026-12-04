using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Park;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.UI.Application.Interfaces
{
    public interface IParkSettingsService
    {
        Task<ApiResponse<ParkSettingsResponse>> GetAsync();
        Task<ApiResponse<object>> UpdateAsync(UpdateParkSettingsRequest request);
        Task<ApiResponse<object>> AddTouristTaxRateAsync(AddTouristTaxRateRequest request);
        Task<ApiResponse<object>> AddPetFeeRateAsync(AddPetFeeRateRequest request);
        Task<ApiResponse<object>> CreateSeasonAsync(SaveSeasonRequest request);
        Task<ApiResponse<object>> UpdateSeasonAsync(Guid id, SaveSeasonRequest request);
        Task<ApiResponse<object>> DeleteSeasonAsync(Guid id);
        Task<ApiResponse<object>> UpdateTypePricesAsync(string slug, UpdateTypePricesRequest request);

        // US-58: the pool tab.
        Task<ApiResponse<PoolSettingsResponse>> GetPoolAsync();
        Task<ApiResponse<PoolChangeResponse>> UpdatePoolStandardAsync(SavePoolStandardRequest request);
        Task<ApiResponse<PoolChangeResponse>> UpdatePoolWeekdaysAsync(SavePoolWeekdaysRequest request);
        Task<ApiResponse<PoolChangeResponse>> AddPoolExceptionAsync(SavePoolExceptionRequest request);
        Task<ApiResponse<PoolChangeResponse>> DeletePoolExceptionAsync(Guid id, bool confirm);
    }
}
