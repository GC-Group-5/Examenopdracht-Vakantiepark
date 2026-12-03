using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Extensions
{
    public static class PoolScheduleExtensions
    {
        public static SavePoolStandardRequest ToPoolStandardRequest(this ParkSettings settings) => new()
        {
            OpensAt = settings.PoolOpensAt,
            ClosesAt = settings.PoolClosesAt,
            SlotMinutes = settings.SwimSlotMinutes,
            Capacity = settings.SwimSlotDefaultCapacity,
        };

        // A weekday without a stored rule follows the standard: not closed and every field empty.
        public static SavePoolWeekdayRequest ToRequest(this PoolWeekdaySchedule? weekday, DayOfWeek day) => new()
        {
            Day = day,
            IsClosed = weekday?.IsClosed ?? false,
            OpensAt = weekday?.OpensAt,
            ClosesAt = weekday?.ClosesAt,
            Capacity = weekday?.Capacity,
        };

        // Nothing to store when the day simply follows the standard.
        public static bool FollowsStandard(this SavePoolWeekdayRequest request)
            => !request.IsClosed && request.OpensAt is null && request.ClosesAt is null && request.Capacity is null;

        // A closed day keeps no times or capacity, so reopening it later starts from the standard.
        public static void Apply(this PoolWeekdaySchedule weekday, SavePoolWeekdayRequest request)
        {
            weekday.Day = request.Day;
            weekday.IsClosed = request.IsClosed;
            weekday.OpensAt = request.IsClosed ? null : request.OpensAt;
            weekday.ClosesAt = request.IsClosed ? null : request.ClosesAt;
            weekday.Capacity = request.IsClosed ? null : request.Capacity;
        }

        // Called after validation, so both dates are filled in.
        public static PoolScheduleException ToEntity(this SavePoolExceptionRequest request) => new()
        {
            StartDate = request.StartDate!.Value,
            EndDate = request.EndDate!.Value,
            IsClosed = request.IsClosed,
            OpensAt = request.IsClosed ? null : request.OpensAt,
            ClosesAt = request.IsClosed ? null : request.ClosesAt,
            Capacity = request.IsClosed ? null : request.Capacity,
            Reason = request.Reason.Trim(),
        };

        public static PoolExceptionResponse ToResponse(this PoolScheduleException exception) => new()
        {
            Id = exception.Id,
            StartDate = exception.StartDate,
            EndDate = exception.EndDate,
            IsClosed = exception.IsClosed,
            OpensAt = exception.OpensAt,
            ClosesAt = exception.ClosesAt,
            Capacity = exception.Capacity,
            Reason = exception.Reason,
        };

        // Needs the reservation's SwimSlot and Booking loaded.
        public static AffectedSwimReservationResponse ToAffectedResponse(this SwimReservation reservation) => new()
        {
            Date = reservation.SwimSlot.Date,
            StartTime = reservation.SwimSlot.StartTime,
            EndTime = reservation.SwimSlot.EndTime,
            BookingNumber = reservation.Booking.BookingNumber,
            GuestName = reservation.Booking.Name,
            NumberOfPeople = reservation.NumberOfPeople,
        };
    }
}
