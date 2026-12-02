using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Interfaces
{
    // US-58: the beheerder sets the pool's standard day, weekday rules and exceptions. A change that closes or
    // shortens days with reservations returns those reservations first and is only saved when confirmed.
    public interface IPoolScheduleService
    {
        Task<PoolSettingsResponse> GetAsync();
        Task<PoolChangeResponse> UpdateStandardAsync(SavePoolStandardRequest request);
        Task<PoolChangeResponse> UpdateWeekdaysAsync(SavePoolWeekdaysRequest request);
        Task<PoolChangeResponse> AddExceptionAsync(SavePoolExceptionRequest request);
        Task<PoolChangeResponse> DeleteExceptionAsync(Guid id, bool confirmAffectedReservations);
    }
}
