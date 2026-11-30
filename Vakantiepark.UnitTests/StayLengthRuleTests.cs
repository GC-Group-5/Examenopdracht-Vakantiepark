using Vakantiepark.Application.Helpers;
using Vakantiepark.Domain.Entities;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-52: at most 21 nights when a stay touches the high season, otherwise at most 42.
    // The high-season minimum is covered through the booking service in HighSeasonMinimumNightsTests.
    public class StayLengthRuleTests
    {
        private static readonly DateOnly SpringArrival = new DateOnly(2027, 3, 1);
        private static readonly DateOnly ArrivalBeforeSummer = new DateOnly(2027, 6, 20);
        private readonly ParkSettings _settings = TestData.CreateParkSettings();
        private readonly Season _summer = TestData.CreateSeason(x =>
        {
            x.Name = "Zomervakantie 2027";
            x.StartDate = new DateOnly(2027, 7, 3);
            x.EndDate = new DateOnly(2027, 8, 29);
            x.IsHighSeason = true;
        });

        [Fact]
        public void GetMessage_ExactlyMaximumNightsOutsideHighSeason_ReturnsNull()
        {
            Assert.Null(GetMessage(SpringArrival, 42));
        }

        [Fact]
        public void GetMessage_OneNightAboveMaximum_ReturnsMaximumMessage()
        {
            Assert.Equal("Een verblijf mag maximaal 42 nachten duren.", GetMessage(SpringArrival, 43));
        }

        [Fact]
        public void GetMessage_PartlyInHighSeasonAtHighSeasonMaximum_ReturnsNull()
        {
            Assert.Null(GetMessage(ArrivalBeforeSummer, 21));
        }

        [Fact]
        public void GetMessage_PartlyInHighSeasonAboveHighSeasonMaximum_ReturnsHighSeasonMaximumMessage()
        {
            Assert.Equal("In het hoogseizoen (Zomervakantie 2027) mag een boeking maximaal 21 nachten zijn.", GetMessage(ArrivalBeforeSummer, 22));
        }

        private string? GetMessage(DateOnly arrivalDate, int nights)
            => StayLengthRule.GetMessage([_summer], _settings, arrivalDate, arrivalDate.AddDays(nights));
    }
}
