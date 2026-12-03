using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Application.Helpers
{
    // US-58: which rule decides a date. An exception for the date wins, then the rule for the weekday, then the
    // standard in ParkSettings. An empty field in an exception or weekday rule falls back to the next rule.
    public class PoolRules
    {
        private readonly TimeOnly StandardOpensAt;
        private readonly TimeOnly StandardClosesAt;
        private readonly int StandardCapacity;
        private readonly List<PoolWeekdaySchedule> Weekdays;
        private readonly List<PoolScheduleException> Exceptions;

        public PoolRules(TimeOnly opensAt, TimeOnly closesAt, int slotMinutes, int capacity, IEnumerable<PoolWeekdaySchedule> weekdays, IEnumerable<PoolScheduleException> exceptions)
        {
            StandardOpensAt = opensAt;
            StandardClosesAt = closesAt;
            SlotMinutes = slotMinutes;
            StandardCapacity = capacity;
            Weekdays = weekdays.ToList();
            Exceptions = exceptions.ToList();
        }

        public int SlotMinutes { get; }

        public static PoolRules From(ParkSettings settings, IEnumerable<PoolWeekdaySchedule> weekdays, IEnumerable<PoolScheduleException> exceptions)
            => new PoolRules(settings.PoolOpensAt, settings.PoolClosesAt, settings.SwimSlotMinutes, settings.SwimSlotDefaultCapacity, weekdays, exceptions);

        // Exceptions never overlap (PoolScheduleValidation), so at most one applies.
        public PoolDay GetDay(DateOnly date)
        {
            PoolScheduleException? exception = Exceptions.FirstOrDefault(x => x.StartDate <= date && date <= x.EndDate);
            PoolWeekdaySchedule? weekday = Weekdays.FirstOrDefault(x => x.Day == date.DayOfWeek);

            if (exception is { IsClosed: true })
                return new PoolDay() { IsClosed = true, Reason = exception.Reason };

            // An exception may open the pool on a weekday that is usually closed.
            if (exception is null && weekday is { IsClosed: true })
                return new PoolDay() { IsClosed = true };

            PoolWeekdaySchedule? openWeekday = weekday is { IsClosed: false } ? weekday : null;
            return new PoolDay()
            {
                OpensAt = exception?.OpensAt ?? openWeekday?.OpensAt ?? StandardOpensAt,
                ClosesAt = exception?.ClosesAt ?? openWeekday?.ClosesAt ?? StandardClosesAt,
                Capacity = exception?.Capacity ?? openWeekday?.Capacity ?? StandardCapacity,
                Reason = exception?.Reason,
            };
        }

        // Blocks of SlotMinutes from opening; a block that would run past closing time is left out.
        public List<SwimSlot> CreateSwimSlots(DateOnly date)
        {
            PoolDay day = GetDay(date);
            if (day.IsClosed || SlotMinutes <= 0)
                return [];

            TimeSpan duration = TimeSpan.FromMinutes(SlotMinutes);
            TimeSpan closesAt = day.ClosesAt.ToTimeSpan();
            List<SwimSlot> slots = [];

            for (TimeSpan start = day.OpensAt.ToTimeSpan(); start + duration <= closesAt; start += duration)
            {
                slots.Add(new SwimSlot()
                {
                    Date = date,
                    StartTime = TimeOnly.FromTimeSpan(start),
                    EndTime = TimeOnly.FromTimeSpan(start + duration),
                    Capacity = day.Capacity,
                });
            }

            return slots;
        }

        // A stored slot stays when the pool is open on its date and the whole slot fits within the opening times.
        public bool Keeps(SwimSlot slot)
        {
            PoolDay day = GetDay(slot.Date);
            return !day.IsClosed && slot.StartTime >= day.OpensAt && slot.EndTime <= day.ClosesAt;
        }

        // The same rules without the exceptions, to check the usual week on its own.
        public PoolRules WithoutExceptions()
            => new PoolRules(StandardOpensAt, StandardClosesAt, SlotMinutes, StandardCapacity, Weekdays, []);
    }
}
