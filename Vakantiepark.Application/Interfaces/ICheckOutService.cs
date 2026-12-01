using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Interfaces
{
    // US-49: reception checks a guest out, settles the security deposit and writes down any damage.
    public interface ICheckOutService
    {
        Task CheckOutAsync(Guid bookingId, StaffCheckOutRequest request, Guid staffUserId);
    }
}
