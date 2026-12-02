using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Extensions
{
    public static class SwimReservationExtensions
    {
        // US-24: the reservation needs its SwimSlot loaded.
        public static MySwimReservationResponse ToMyResponse(this SwimReservation reservation, ParkSettings settings, DateTimeOffset parkNow) => new()
        {
            Id = reservation.Id,
            SwimSlotId = reservation.SwimSlotId,
            Date = reservation.SwimSlot.Date,
            StartTime = reservation.SwimSlot.StartTime,
            EndTime = reservation.SwimSlot.EndTime,
            NumberOfPeople = reservation.NumberOfPeople,
            CanCancel = reservation.SwimSlot.IsCancellable(settings, parkNow),
        };
    }
}
