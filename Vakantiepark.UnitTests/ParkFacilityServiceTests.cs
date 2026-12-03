using Moq;
using Vakantiepark.Application.Services;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Park;
using Xunit;

namespace Vakantiepark.UnitTests
{
    public class ParkFacilityServiceTests
    {
        private readonly Mock<IParkFacilityRepository> _parkFacilityRepository = new Mock<IParkFacilityRepository>();
        private readonly Mock<IRepository<ParkSettings>> _parkSettingsRepository = new Mock<IRepository<ParkSettings>>();

        // November: the park runs on CET, UTC+1.
        private ParkFacilityService CreateService(DateTime utcNow)
            => new ParkFacilityService(_parkFacilityRepository.Object, _parkSettingsRepository.Object, new FixedTimeProvider(new DateTimeOffset(utcNow, TimeSpan.Zero)));

        private void SetFacilities(params ParkFacility[] facilities)
        {
            _parkFacilityRepository.Setup(repository => repository.GetAllWithOpeningTimesAsync()).ReturnsAsync(facilities.ToList());
            foreach (ParkFacility facility in facilities)
            {
                _parkFacilityRepository.Setup(repository => repository.GetByIdAsync(facility.Id)).ReturnsAsync(facility);
                _parkFacilityRepository.Setup(repository => repository.GetWithOpeningTimesAsync(facility.Id)).ReturnsAsync(facility);
            }
        }

        private static ParkFacility CreateShop() => new()
        {
            Name = "Parkwinkel",
            Category = ParkFacilityCategory.Supermarket,
            OpeningTimes = [
                new FacilityOpeningTime { Day = DayOfWeek.Monday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(19, 0) },
                new FacilityOpeningTime { Day = DayOfWeek.Tuesday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(19, 0) },
                new FacilityOpeningTime { Day = DayOfWeek.Wednesday },
                new FacilityOpeningTime { Day = DayOfWeek.Thursday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(19, 0) },
                new FacilityOpeningTime { Day = DayOfWeek.Friday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(20, 0) },
                new FacilityOpeningTime { Day = DayOfWeek.Saturday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(20, 0) },
                new FacilityOpeningTime { Day = DayOfWeek.Sunday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(18, 0) },
            ],
        };

        [Fact]
        public async Task GetFaultPhoneNumberAsync_ReturnsTheNumberFromTheParkSettings()
        {
            _parkSettingsRepository.Setup(repository => repository.GetAllAsync())
                .ReturnsAsync([TestData.CreateParkSettings(settings => settings.FaultPhoneNumber = "06 87654321")]);

            string result = await CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).GetFaultPhoneNumberAsync();

            Assert.Equal("06 87654321", result);
        }

        [Fact]
        public async Task GetAllAsync_ParkTimeWithinOpeningHours_IsOpen()
        {
            SetFacilities(CreateShop());

            // Monday 08:30 park time.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 23, 7, 30, 0)).GetAllAsync();

            Assert.True(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_AfterClosingTime_IsClosed()
        {
            SetFacilities(CreateShop());

            // Monday 19:30 park time: the shop closed at 19:00.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 23, 18, 30, 0)).GetAllAsync();

            Assert.False(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_SameClockTimeOnAnotherWeekday_IsOpen()
        {
            SetFacilities(CreateShop());

            // 19:30 park time on Friday is still inside the longer Friday hours.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 27, 18, 30, 0)).GetAllAsync();

            Assert.True(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_ClosedWeekday_IsClosed()
        {
            SetFacilities(CreateShop());

            // Wednesday 12:00 park time: the weekday is closed, whatever the clock says.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 25, 11, 0, 0)).GetAllAsync();

            Assert.False(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_OpeningOverMidnight_BeforeMidnight_IsOpen()
        {
            SetFacilities(new ParkFacility
            {
                Name = "Nachthok",
                Category = ParkFacilityCategory.FoodAndDrink,
                OpeningTimes = [new FacilityOpeningTime { Day = DayOfWeek.Friday, OpensAt = new TimeOnly(22, 0), ClosesAt = new TimeOnly(1, 0) }],
            });

            // Friday 23:30 park time.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 27, 22, 30, 0)).GetAllAsync();

            Assert.True(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_OpeningOverMidnight_AfterMidnight_IsOpen()
        {
            SetFacilities(new ParkFacility
            {
                Name = "Nachthok",
                Category = ParkFacilityCategory.FoodAndDrink,
                OpeningTimes = [new FacilityOpeningTime { Day = DayOfWeek.Friday, OpensAt = new TimeOnly(22, 0), ClosesAt = new TimeOnly(1, 0) }],
            });

            // Saturday 00:30 park time: still inside the Friday night window.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 27, 23, 30, 0)).GetAllAsync();

            Assert.True(Assert.Single(result).IsOpen);
        }

        // The next day has its own daytime hours: the night that started yesterday still counts.
        [Fact]
        public async Task GetAllAsync_OpeningOverMidnight_AfterMidnightNextDayOpensLater_IsOpen()
        {
            SetFacilities(new ParkFacility
            {
                Name = "Nachthok",
                Category = ParkFacilityCategory.FoodAndDrink,
                OpeningTimes =
                [
                    new FacilityOpeningTime { Day = DayOfWeek.Friday, OpensAt = new TimeOnly(22, 0), ClosesAt = new TimeOnly(1, 0) },
                    new FacilityOpeningTime { Day = DayOfWeek.Saturday, OpensAt = new TimeOnly(17, 0), ClosesAt = new TimeOnly(22, 0) },
                ],
            });

            // Saturday 00:30 park time.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 27, 23, 30, 0)).GetAllAsync();

            Assert.True(Assert.Single(result).IsOpen);
        }

        // Today's night has not started yet, and yesterday was closed.
        [Fact]
        public async Task GetAllAsync_TodayOpensTonightAndYesterdayClosed_AfterMidnight_IsClosed()
        {
            SetFacilities(new ParkFacility
            {
                Name = "Nachthok",
                Category = ParkFacilityCategory.FoodAndDrink,
                OpeningTimes =
                [
                    new FacilityOpeningTime { Day = DayOfWeek.Friday },
                    new FacilityOpeningTime { Day = DayOfWeek.Saturday, OpensAt = new TimeOnly(22, 0), ClosesAt = new TimeOnly(1, 0) },
                ],
            });

            // Saturday 00:30 park time.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 27, 23, 30, 0)).GetAllAsync();

            Assert.False(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_OpeningOverMidnight_AfterClosing_IsClosed()
        {
            SetFacilities(new ParkFacility
            {
                Name = "Nachthok",
                Category = ParkFacilityCategory.FoodAndDrink,
                OpeningTimes = [new FacilityOpeningTime { Day = DayOfWeek.Friday, OpensAt = new TimeOnly(22, 0), ClosesAt = new TimeOnly(1, 0) }],
            });

            // Saturday 01:30 park time: the Friday night window ended at 01:00.
            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 28, 0, 30, 0)).GetAllAsync();

            Assert.False(Assert.Single(result).IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_EndedActivity_IsLeftOut()
        {
            DateTime utcNow = new DateTime(2026, 11, 23, 12, 0, 0, DateTimeKind.Utc);
            SetFacilities(
                new ParkFacility { Name = "Bingoavond", Category = ParkFacilityCategory.Activity, StartsAt = utcNow.AddDays(-1), EndsAt = utcNow.AddDays(-1).AddHours(2) },
                new ParkFacility { Name = "Speurtocht", Category = ParkFacilityCategory.Activity, StartsAt = utcNow.AddHours(-1), EndsAt = utcNow.AddHours(1) });

            List<ParkFacilityResponse> result = await CreateService(utcNow).GetAllAsync();

            ParkFacilityResponse activity = Assert.Single(result);
            Assert.Equal("Speurtocht", activity.Name);
            Assert.True(activity.IsOpen);
        }

        [Fact]
        public async Task GetAllAsync_ReturnsEveryWeekdayAndExtraRule()
        {
            ParkFacility restaurant = CreateShop();
            restaurant.ExtraRule = "Keuken sluit om 21:30";
            SetFacilities(restaurant);

            List<ParkFacilityResponse> result = await CreateService(new DateTime(2026, 11, 23, 7, 30, 0)).GetAllAsync();

            ParkFacilityResponse shop = Assert.Single(result);
            Assert.Equal(7, shop.Days.Count);
            Assert.Equal("Keuken sluit om 21:30", shop.ExtraRule);
            FacilityDayResponse wednesday = shop.Days.Find(day => day.Day == DayOfWeek.Wednesday)!;
            Assert.Null(wednesday.OpensAt);
        }

        private static ParkFacilityUpsertRequest CreateRequest(params FacilityDayRequest[] days) => new()
        {
            Name = "Snackbar",
            Description = "Broodjes en snacks",
            Category = "FoodAndDrink",
            Location = "Plein",
            Days = days.ToList(),
        };

        [Fact]
        public async Task CreateAsync_Activity_ThrowsArgumentException()
        {
            ParkFacilityUpsertRequest request = CreateRequest();
            request.Category = "Activity";

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).CreateAsync(request));

            Assert.Equal("Kies een categorie: horeca, supermarkt of voorziening.", exception.Message);
            _parkFacilityRepository.Verify(repository => repository.AddAsync(It.IsAny<ParkFacility>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_SameWeekdayTwice_ThrowsArgumentException()
        {
            ParkFacilityUpsertRequest request = CreateRequest(
                new FacilityDayRequest { Day = DayOfWeek.Monday },
                new FacilityDayRequest { Day = DayOfWeek.Monday });

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).CreateAsync(request));

            Assert.Equal("Elke weekdag mag maar één keer voorkomen.", exception.Message);
        }

        [Fact]
        public async Task CreateAsync_HalfFilledDay_ThrowsArgumentException()
        {
            ParkFacilityUpsertRequest request = CreateRequest(new FacilityDayRequest { Day = DayOfWeek.Monday, OpensAt = new TimeOnly(12, 0) });

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).CreateAsync(request));

            Assert.Equal("Zet voor maandag beide tijden neer, of vink gesloten aan.", exception.Message);
        }

        [Fact]
        public async Task CreateAsync_OpensAndClosesAtTheSameTime_ThrowsArgumentException()
        {
            ParkFacilityUpsertRequest request = CreateRequest(new FacilityDayRequest { Day = DayOfWeek.Monday, OpensAt = new TimeOnly(12, 0), ClosesAt = new TimeOnly(12, 0) });

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).CreateAsync(request));

            Assert.Equal("De openings- en sluitingstijd van maandag moeten verschillen.", exception.Message);
        }

        [Fact]
        public async Task CreateAsync_StoresARowPerWeekdayAndSkippedDaysAreClosed()
        {
            ParkFacilityUpsertRequest request = new()
            {
                Name = "Snackbar",
                Description = "Broodjes en snacks",
                Category = "Facility",
                Location = "Plein",
                Days = [new FacilityDayRequest { Day = DayOfWeek.Friday, OpensAt = new TimeOnly(12, 0), ClosesAt = new TimeOnly(20, 0) }],
            };

            ParkFacilityResponse result = await CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).CreateAsync(request);

            Assert.Equal(7, result.Days.Count);
            Assert.Equal(new TimeOnly(12, 0), result.Days.Find(day => day.Day == DayOfWeek.Friday)!.OpensAt);
            Assert.Null(result.Days.Find(day => day.Day == DayOfWeek.Monday)!.OpensAt);
            _parkFacilityRepository.Verify(repository => repository.AddAsync(It.IsAny<ParkFacility>()), Times.Once);
        }

        [Fact]
        public async Task UpdateAsync_UnknownId_IsNotFound()
        {
            ParkFacilityUpsertRequest request = new() { Name = "Hoekje", Description = "Snacks", Category = "FoodAndDrink", Location = "Plein", Days = [] };

            await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).UpdateAsync(Guid.NewGuid(), request));
        }

        [Fact]
        public async Task UpdateAsync_ReplacesTheWeekSchedule()
        {
            ParkFacility shop = CreateShop();
            shop.Id = Guid.NewGuid();
            SetFacilities(shop);

            ParkFacilityUpsertRequest request = new()
            {
                Name = "Parkmarkt",
                Description = "Boodschappen en bakkerij",
                Category = "Supermarket",
                Location = "Parkcentrum",
                ExtraRule = "Bij de kassa ook ansichtkaarten",
                Days = [new FacilityDayRequest { Day = DayOfWeek.Saturday, OpensAt = new TimeOnly(8, 0), ClosesAt = new TimeOnly(20, 0) }],
            };

            ParkFacilityResponse result = await CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).UpdateAsync(shop.Id, request);

            Assert.Equal("Parkmarkt", result.Name);
            Assert.Equal(7, result.Days.Count);
            Assert.Equal(new TimeOnly(20, 0), result.Days.Find(day => day.Day == DayOfWeek.Saturday)!.ClosesAt);
            Assert.Null(result.Days.Find(day => day.Day == DayOfWeek.Friday)!.OpensAt);
            Assert.Equal("Bij de kassa ook ansichtkaarten", shop.ExtraRule);
            _parkFacilityRepository.Verify(repository => repository.UpdateAsync(shop), Times.Once);
        }

        [Fact]
        public async Task DeleteAsync_UnknownId_IsNotFound()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).DeleteAsync(Guid.NewGuid()));
        }

        [Fact]
        public async Task DeleteAsync_RemovesTheFacilityFromTheApp()
        {
            ParkFacility shop = CreateShop();
            shop.Id = Guid.NewGuid();
            SetFacilities(shop);

            await CreateService(new DateTime(2026, 11, 23, 12, 0, 0)).DeleteAsync(shop.Id);

            _parkFacilityRepository.Verify(repository => repository.DeleteAsync(shop), Times.Once);
        }
    }
}
