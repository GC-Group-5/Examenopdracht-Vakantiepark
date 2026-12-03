using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.Application.Extensions
{
    public static class ParkFacilityExtensions
    {
        // parkNow is in park time: DateTime gives the clock on the park, UtcDateTime compares with activities.
        public static bool IsOpenAt(this ParkFacility facility, DateTimeOffset parkNow)
        {
            if (facility.StartsAt is not null && facility.EndsAt is not null)
                return facility.StartsAt <= parkNow.UtcDateTime && parkNow.UtcDateTime < facility.EndsAt;

            TimeOnly time = TimeOnly.FromDateTime(parkNow.DateTime);
            DayOfWeek today = parkNow.DateTime.DayOfWeek;
            DayOfWeek yesterday = (DayOfWeek)(((int)today + 6) % 7);

            // US-28: today's times only count from today's opening time; times that run past midnight,
            // like 22:00 – 01:00, belong to the evening they start in.
            FacilityOpeningTime? todayTimes = facility.OpeningTimes.Find(times => times.Day == today);
            bool openToday = todayTimes?.OpensAt is TimeOnly opens
                && todayTimes.ClosesAt is TimeOnly closes
                && time >= opens
                && (closes < opens || time < closes);

            // Yesterday's night can still be running after midnight, like Friday 22:00 – 01:00 on Saturday 00:30,
            // whatever today's own times are.
            FacilityOpeningTime? yesterdayTimes = facility.OpeningTimes.Find(times => times.Day == yesterday);
            bool openFromYesterday = yesterdayTimes?.OpensAt is TimeOnly nightOpens
                && yesterdayTimes.ClosesAt is TimeOnly nightCloses
                && nightCloses < nightOpens
                && time < nightCloses;

            return openToday || openFromYesterday;
        }

        public static ParkFacilityResponse ToResponse(this ParkFacility facility, DateTimeOffset parkNow) => new()
        {
            Id = facility.Id,
            Name = facility.Name,
            Description = facility.Description,
            Category = facility.Category.ToString(),
            Location = facility.Location,
            PhotoUrl = facility.PhotoUrl,
            StartsAt = facility.StartsAt,
            EndsAt = facility.EndsAt,
            // Monday first, as in a Dutch week; DayOfWeek starts on Sunday.
            Days = facility.OpeningTimes
                .OrderBy(times => ((int)times.Day + 6) % 7)
                .Select(times => new FacilityDayResponse
                {
                    Day = times.Day,
                    OpensAt = times.OpensAt,
                    ClosesAt = times.ClosesAt,
                })
                .ToList(),
            ExtraRule = facility.ExtraRule,
            IsOpen = facility.IsOpenAt(parkNow),
        };
    }
}
