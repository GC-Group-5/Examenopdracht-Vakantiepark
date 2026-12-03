using Vakantiepark.Shared.DTOs.Maintenance;

namespace Vakantiepark.Application.Interfaces
{
    public interface IMaintenancePeriodService
    {
        Task<MaintenanceUnitOverviewResponse> GetOverviewAsync(string accommodationUnitCode);

        // US-55: the units with a running or coming period, with those periods.
        Task<List<MaintenanceUnitOverviewResponse>> GetCurrentAsync();
        Task<MaintenancePeriodSaveResult> CreateAsync(CreateMaintenancePeriodRequest request);
        Task<MaintenancePeriodSaveResult> UpdateAsync(Guid id, UpdateMaintenancePeriodRequest request);
        Task EndAsync(Guid id);
    }
}
