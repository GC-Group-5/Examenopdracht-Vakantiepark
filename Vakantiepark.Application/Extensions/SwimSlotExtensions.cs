using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Extensions
{
    public static class SwimSlotExtensions
    {
        // A guest sees a slot only when it has not started yet and lies between his arrival and departure time.
        public static bool IsAvailableTo(this SwimSlot slot, Booking booking, DateTimeOffset parkNow)
        {
            DateOnly parkToday = DateOnly.FromDateTime(parkNow.DateTime);

            if (slot.Date < booking.ArrivalDate || slot.Date > booking.DepartureDate)
                return false;

            if (slot.Date == booking.ArrivalDate && slot.StartTime < booking.ArrivalTime)
                return false;

            if (slot.Date == booking.DepartureDate && slot.EndTime > booking.DepartureTime)
                return false;

            if (slot.Date < parkToday)
                return false;

            return slot.Date > parkToday || slot.StartTime > TimeOnly.FromDateTime(parkNow.DateTime);
        }

        // US-25: the reservations may be those of the whole day; each needs its Booking loaded.
        public static SwimManagementSlotResponse ToManagementResponse(this SwimSlot slot, List<SwimReservation> reservations, DateTimeOffset parkNow)
        {
            List<SwimReservation> ofSlot = reservations.Where(reservation => reservation.SwimSlotId == slot.Id).ToList();
            int reservedPlaces = ofSlot.Sum(reservation => reservation.NumberOfPeople);

            return new SwimManagementSlotResponse()
            {
                Id = slot.Id,
                Date = slot.Date,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity,
                ReservedPlaces = reservedPlaces,
                PlacesOverCapacity = Math.Max(reservedPlaces - slot.Capacity, 0),
                CapacityChangeReason = slot.CapacityChangeReason,
                HasStarted = slot.HasStarted(parkNow),
                Reservations = ofSlot
                    .Select(reservation => new SwimReservationResponse()
                    {
                        Id = reservation.Id,
                        BookingId = reservation.BookingId,
                        GuestName = reservation.Booking.Name,
                        BookingNumber = reservation.Booking.BookingNumber,
                        NumberOfPeople = reservation.NumberOfPeople,
                    })
                    .ToList(),
            };
        }

        public static bool HasStarted(this SwimSlot slot, DateTimeOffset parkNow)
        {
            DateOnly parkToday = DateOnly.FromDateTime(parkNow.DateTime);
            return slot.Date < parkToday || (slot.Date == parkToday && slot.StartTime <= TimeOnly.FromDateTime(parkNow.DateTime));
        }

        // US-23: what is reserved comes off the capacity; a capacity lowered later never shows below zero.
        public static SwimSlotResponse ToResponse(this SwimSlot slot, int reservedPlaces) => new()
        {
            Id = slot.Id,
            StartTime = slot.StartTime,
            EndTime = slot.EndTime,
            Capacity = slot.Capacity,
            RemainingPlaces = Math.Max(slot.Capacity - reservedPlaces, 0),
            IsFull = slot.Capacity - reservedPlaces <= 0,
        };
    }
}
