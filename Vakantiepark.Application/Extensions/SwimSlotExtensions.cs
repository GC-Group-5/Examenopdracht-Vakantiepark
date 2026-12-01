using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Extensions
{
    public static class SwimSlotExtensions
    {
        // Slots follow each other from opening time; a slot that would run past closing time is left out.
        public static List<SwimSlot> CreateSwimSlots(this ParkSettings settings, DateOnly date)
        {
            if (settings.SwimSlotMinutes <= 0)
                throw new InvalidOperationException("The swim slot duration must be positive.");

            TimeSpan duration = TimeSpan.FromMinutes(settings.SwimSlotMinutes);
            TimeSpan closesAt = settings.PoolClosesAt.ToTimeSpan();
            List<SwimSlot> slots = [];

            for (TimeSpan start = settings.PoolOpensAt.ToTimeSpan(); start + duration <= closesAt; start += duration)
            {
                slots.Add(new SwimSlot
                {
                    Date = date,
                    StartTime = TimeOnly.FromTimeSpan(start),
                    EndTime = TimeOnly.FromTimeSpan(start + duration),
                    Capacity = settings.SwimSlotDefaultCapacity,
                });
            }

            return slots;
        }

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

        public static SwimSlotResponse ToResponse(this SwimSlot slot, Guid bookingId, int maxPeople)
        {
            int occupiedPeople = slot.Reservations
                .Where(reservation => reservation.DeletedAt is null && reservation.Booking.DeletedAt is null)
                .Sum(reservation => reservation.NumberOfPeople);
            SwimReservation? ownReservation = slot.Reservations
                .Where(reservation => reservation.DeletedAt is null
                    && reservation.Booking.DeletedAt is null
                    && reservation.BookingId == bookingId)
                .FirstOrDefault();
            int remainingPlaces = Math.Max(0, slot.Capacity - occupiedPeople);

            return new SwimSlotResponse
            {
                Id = slot.Id,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity,
                OccupiedPeople = occupiedPeople,
                RemainingPlaces = remainingPlaces,
                MaxPeople = Math.Min(maxPeople, remainingPlaces),
                ReservationId = ownReservation?.Id,
                ReservedPeople = ownReservation?.NumberOfPeople,
                IsFull = remainingPlaces == 0,
            };
        }

        public static SwimManagementSlotResponse ToManagementResponse(this SwimSlot slot)
        {
            int occupiedPeople = slot.Reservations
                .Where(reservation => reservation.DeletedAt is null && reservation.Booking.DeletedAt is null)
                .Sum(reservation => reservation.NumberOfPeople);

            return new SwimManagementSlotResponse
            {
                Id = slot.Id,
                Date = slot.Date,
                StartTime = slot.StartTime,
                EndTime = slot.EndTime,
                Capacity = slot.Capacity,
                OccupiedPeople = occupiedPeople,
                GuestsOverCapacity = Math.Max(0, occupiedPeople - slot.Capacity),
                CapacityChangeReason = slot.CapacityChangeReason,
                Reservations = slot.Reservations
                    .Where(reservation => reservation.DeletedAt is null && reservation.Booking.DeletedAt is null)
                    .OrderBy(reservation => reservation.Booking.Name)
                    .Select(reservation => new SwimReservationResponse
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
    }
}
