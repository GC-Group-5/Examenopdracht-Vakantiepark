using Vakantiepark.Application.Helpers;
using Vakantiepark.Domain.Entities;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-58: an exception wins over the weekday rule, which wins over the standard.
    public class PoolRulesTests
    {
        // Tuesday 1 December 2026.
        private static readonly DateOnly Tuesday = new DateOnly(2026, 12, 1);

        private readonly ParkSettings _settings = TestData.CreateParkSettings();

        [Fact]
        public void GetDay_NoRules_UsesTheStandard()
        {
            PoolDay result = PoolRules.From(_settings, [], []).GetDay(Tuesday);

            Assert.False(result.IsClosed);
            Assert.Equal(new TimeOnly(9, 0), result.OpensAt);
            Assert.Equal(new TimeOnly(21, 0), result.ClosesAt);
            Assert.Equal(80, result.Capacity);
        }

        [Fact]
        public void GetDay_WeekdayRule_OverridesOnlyItsOwnFields()
        {
            PoolWeekdaySchedule tuesday = new PoolWeekdaySchedule() { Day = DayOfWeek.Tuesday, ClosesAt = new TimeOnly(18, 0), Capacity = 40 };

            PoolDay result = PoolRules.From(_settings, [tuesday], []).GetDay(Tuesday);

            Assert.Equal(new TimeOnly(9, 0), result.OpensAt);
            Assert.Equal(new TimeOnly(18, 0), result.ClosesAt);
            Assert.Equal(40, result.Capacity);
        }

        [Fact]
        public void GetDay_WeekdayRuleOnAnotherDay_UsesTheStandard()
        {
            PoolWeekdaySchedule monday = new PoolWeekdaySchedule() { Day = DayOfWeek.Monday, IsClosed = true };

            PoolDay result = PoolRules.From(_settings, [monday], []).GetDay(Tuesday);

            Assert.False(result.IsClosed);
        }

        [Fact]
        public void GetDay_PeriodException_WinsOverTheWeekdayRule()
        {
            PoolWeekdaySchedule tuesday = new PoolWeekdaySchedule() { Day = DayOfWeek.Tuesday, Capacity = 40 };
            PoolScheduleException holiday = new PoolScheduleException() { StartDate = Tuesday.AddDays(-3), EndDate = Tuesday.AddDays(3), Capacity = 120, Reason = "Kerstvakantie" };

            PoolDay result = PoolRules.From(_settings, [tuesday], [holiday]).GetDay(Tuesday);

            Assert.Equal(120, result.Capacity);
            Assert.Equal("Kerstvakantie", result.Reason);
        }

        [Fact]
        public void GetDay_ClosedException_IsClosedWithItsReason()
        {
            PoolScheduleException closed = new PoolScheduleException() { StartDate = Tuesday, EndDate = Tuesday, IsClosed = true, Reason = "Onderhoud" };

            PoolDay result = PoolRules.From(_settings, [], [closed]).GetDay(Tuesday);

            Assert.True(result.IsClosed);
            Assert.Equal("Onderhoud", result.Reason);
        }

        [Fact]
        public void GetDay_ExceptionOnUsuallyClosedWeekday_OpensWithTheStandard()
        {
            PoolWeekdaySchedule tuesday = new PoolWeekdaySchedule() { Day = DayOfWeek.Tuesday, IsClosed = true };
            PoolScheduleException open = new PoolScheduleException() { StartDate = Tuesday, EndDate = Tuesday, Capacity = 60, Reason = "Feestdag" };

            PoolDay result = PoolRules.From(_settings, [tuesday], [open]).GetDay(Tuesday);

            Assert.False(result.IsClosed);
            Assert.Equal(new TimeOnly(9, 0), result.OpensAt);
            Assert.Equal(60, result.Capacity);
        }

        [Fact]
        public void CreateSwimSlots_ClosedWeekday_HasNoSlots()
        {
            PoolWeekdaySchedule tuesday = new PoolWeekdaySchedule() { Day = DayOfWeek.Tuesday, IsClosed = true };

            List<SwimSlot> result = PoolRules.From(_settings, [tuesday], []).CreateSwimSlots(Tuesday);

            Assert.Empty(result);
        }

        [Fact]
        public void CreateSwimSlots_ShorterDay_FollowsTheRuleTimesAndCapacity()
        {
            PoolWeekdaySchedule tuesday = new PoolWeekdaySchedule() { Day = DayOfWeek.Tuesday, OpensAt = new TimeOnly(12, 0), ClosesAt = new TimeOnly(15, 0), Capacity = 30 };

            List<SwimSlot> result = PoolRules.From(_settings, [tuesday], []).CreateSwimSlots(Tuesday);

            Assert.Equal(2, result.Count);
            Assert.Equal(new TimeOnly(12, 0), result[0].StartTime);
            Assert.All(result, slot => Assert.Equal(30, slot.Capacity));
        }

        [Fact]
        public void Keeps_SlotAfterNewClosingTime_IsNotKept()
        {
            PoolScheduleException shorter = new PoolScheduleException() { StartDate = Tuesday, EndDate = Tuesday, ClosesAt = new TimeOnly(15, 0), Reason = "Personeelsfeest" };
            PoolRules rules = PoolRules.From(_settings, [], [shorter]);

            bool morning = rules.Keeps(new SwimSlot() { Date = Tuesday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30) });
            bool evening = rules.Keeps(new SwimSlot() { Date = Tuesday, StartTime = new TimeOnly(18, 0), EndTime = new TimeOnly(19, 30) });

            Assert.True(morning);
            Assert.False(evening);
        }
    }
}
