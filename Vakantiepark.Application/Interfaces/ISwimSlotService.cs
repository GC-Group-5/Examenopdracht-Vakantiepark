using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Interfaces
{
    public interface ISwimSlotService
    {
        Task<List<SwimDayOptionResponse>> GetDaysAsync(Guid bookingId);
        Task<SwimDayResponse> GetByDateAsync(Guid bookingId, DateOnly date);

        // US-23: returns the day again, so the guest sees the new free places straight away.
        Task<SwimDayResponse> ReserveAsync(Guid bookingId, Guid swimSlotId, CreateSwimReservationRequest request);
    }
}
