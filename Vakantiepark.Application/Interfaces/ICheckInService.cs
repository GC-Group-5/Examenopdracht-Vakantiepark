using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Interfaces
{
    // US-48: reception checks a guest in and fills in the fellow travellers at the desk.
    public interface ICheckInService
    {
        Task CheckInAsync(Guid bookingId, StaffCheckInRequest request, Guid staffUserId);
        Task UpdateTravellersAsync(Guid bookingId, StaffTravellersRequest request, Guid staffUserId);
    }
}
