using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Interfaces
{
    // US-47: staff record the money they received for a booking.
    public interface IPaymentService
    {
        Task RecordAsync(Guid bookingId, RecordPaymentRequest request, Guid staffUserId);
    }
}
