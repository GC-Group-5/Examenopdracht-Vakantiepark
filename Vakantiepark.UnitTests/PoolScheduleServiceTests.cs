using Microsoft.Extensions.Logging;
using Moq;
using Vakantiepark.Application.Services;
using Vakantiepark.Application.Settings;
using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Swimming;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-58: closing or shortening days with reservations only happens after confirmation, and mails the guests.
    public class PoolScheduleServiceTests
    {
        // December: the park runs on CET, so 10:00 UTC is 11:00 on the park.
        private static readonly DateTimeOffset UtcNow = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        private static readonly DateOnly Today = new DateOnly(2026, 12, 1);

        private readonly Mock<IRepository<ParkSettings>> _parkSettingsRepository = new Mock<IRepository<ParkSettings>>();
        private readonly Mock<IRepository<PoolWeekdaySchedule>> _weekdayRepository = new Mock<IRepository<PoolWeekdaySchedule>>();
        private readonly Mock<IRepository<PoolScheduleException>> _exceptionRepository = new Mock<IRepository<PoolScheduleException>>();
        private readonly Mock<ISwimSlotRepository> _swimSlotRepository = new Mock<ISwimSlotRepository>();
        private readonly Mock<ISwimReservationRepository> _swimReservationRepository = new Mock<ISwimReservationRepository>();
        private readonly Mock<IEmailSender> _emailSender = new Mock<IEmailSender>();
        private readonly ParkSettings _settings = TestData.CreateParkSettings();
        private List<PoolScheduleException> _exceptions = [];
        private readonly List<SwimSlot> _storedSlots = [];
        private readonly PoolScheduleService _sut;

        public PoolScheduleServiceTests()
        {
            _parkSettingsRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync(() => [_settings]);
            _weekdayRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync([]);
            _exceptionRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync(() => _exceptions);
            _swimSlotRepository.Setup(repository => repository.GetFromDateAsync(It.IsAny<DateOnly>())).ReturnsAsync(() => _storedSlots);
            _swimReservationRepository.Setup(repository => repository.GetActiveBySlotIdsAsync(It.IsAny<List<Guid>>())).ReturnsAsync([]);

            _sut = new PoolScheduleService(
                _parkSettingsRepository.Object,
                _weekdayRepository.Object,
                _exceptionRepository.Object,
                _swimSlotRepository.Object,
                _swimReservationRepository.Object,
                _emailSender.Object,
                new FrontendSettings { BaseUrl = "https://localhost:4200" },
                new FixedTimeProvider(UtcNow),
                new Mock<ILogger<PoolScheduleService>>().Object);
        }

        [Fact]
        public async Task AddExceptionAsync_ClosesDayWithReservations_AsksForConfirmationAndSavesNothing()
        {
            SwimReservation reservation = StoreReservedSlot(Today.AddDays(2), new TimeOnly(9, 0));

            PoolChangeResponse result = await _sut.AddExceptionAsync(Closed(Today.AddDays(2)));

            Assert.False(result.Saved);
            Assert.True(result.RequiresConfirmation);
            Assert.Equal(reservation.Booking.BookingNumber, Assert.Single(result.AffectedReservations).BookingNumber);
            _exceptionRepository.Verify(repository => repository.AddAsync(It.IsAny<PoolScheduleException>()), Times.Never);
            _swimSlotRepository.Verify(repository => repository.RemoveWithReservationsAsync(It.IsAny<List<SwimSlot>>(), It.IsAny<List<SwimReservation>>()), Times.Never);
            _emailSender.Verify(sender => sender.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task AddExceptionAsync_ClosesDayWithReservationsConfirmed_RemovesThemAndMailsTheGuest()
        {
            SwimReservation reservation = StoreReservedSlot(Today.AddDays(2), new TimeOnly(9, 0));
            SavePoolExceptionRequest request = Closed(Today.AddDays(2));
            request.ConfirmAffectedReservations = true;

            PoolChangeResponse result = await _sut.AddExceptionAsync(request);

            Assert.True(result.Saved);
            Assert.Equal(1, result.CancelledReservations);
            _exceptionRepository.Verify(repository => repository.AddAsync(It.Is<PoolScheduleException>(exception => exception.IsClosed)), Times.Once);
            _swimSlotRepository.Verify(repository => repository.RemoveWithReservationsAsync(
                It.Is<List<SwimSlot>>(slots => slots.Count == 1),
                It.Is<List<SwimReservation>>(reservations => reservations.Single() == reservation)), Times.Once);
            _emailSender.Verify(sender => sender.SendAsync(reservation.Booking.Email, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task AddExceptionAsync_ShorterDay_RemovesOnlySlotsAfterTheNewClosingTime()
        {
            SwimSlot morning = StoreSlot(Today.AddDays(2), new TimeOnly(9, 0));
            SwimSlot evening = StoreSlot(Today.AddDays(2), new TimeOnly(18, 0));
            SavePoolExceptionRequest request = Closed(Today.AddDays(2));
            request.IsClosed = false;
            request.ClosesAt = new TimeOnly(15, 0);

            PoolChangeResponse result = await _sut.AddExceptionAsync(request);

            Assert.True(result.Saved);
            _swimSlotRepository.Verify(repository => repository.RemoveWithReservationsAsync(
                It.Is<List<SwimSlot>>(slots => slots.Single() == evening && !slots.Contains(morning)),
                It.IsAny<List<SwimReservation>>()), Times.Once);
        }

        [Fact]
        public async Task AddExceptionAsync_OnlyMoreCapacity_KeepsTheStoredSlots()
        {
            StoreSlot(Today.AddDays(2), new TimeOnly(9, 0));
            SavePoolExceptionRequest request = Closed(Today.AddDays(2));
            request.IsClosed = false;
            request.Capacity = 120;

            PoolChangeResponse result = await _sut.AddExceptionAsync(request);

            Assert.True(result.Saved);
            _swimSlotRepository.Verify(repository => repository.RemoveWithReservationsAsync(It.IsAny<List<SwimSlot>>(), It.IsAny<List<SwimReservation>>()), Times.Never);
        }

        [Fact]
        public async Task AddExceptionAsync_OverlapsAnotherException_ThrowsArgumentException()
        {
            _exceptions = [new PoolScheduleException() { StartDate = Today.AddDays(1), EndDate = Today.AddDays(5), IsClosed = true, Reason = "Onderhoud" }];

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddExceptionAsync(Closed(Today.AddDays(3))));

            Assert.Equal(PoolScheduleValidation.OverlapMessage, exception.Message);
        }

        [Fact]
        public async Task AddExceptionAsync_StartsInThePast_ThrowsArgumentException()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddExceptionAsync(Closed(Today.AddDays(-1))));

            Assert.Equal(PoolScheduleValidation.StartInPastMessage, exception.Message);
        }

        [Fact]
        public async Task AddExceptionAsync_NoWholeBlockFits_ThrowsArgumentException()
        {
            SavePoolExceptionRequest request = Closed(Today.AddDays(2));
            request.IsClosed = false;
            request.OpensAt = new TimeOnly(9, 0);
            request.ClosesAt = new TimeOnly(10, 0);

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.AddExceptionAsync(request));
        }

        [Fact]
        public async Task UpdateWeekdaysAsync_ClosesMondayWithoutReservations_StoresTheRule()
        {
            SavePoolWeekdaysRequest request = Week();
            request.Weekdays.Single(weekday => weekday.Day == DayOfWeek.Monday).IsClosed = true;

            PoolChangeResponse result = await _sut.UpdateWeekdaysAsync(request);

            Assert.True(result.Saved);
            _weekdayRepository.Verify(repository => repository.AddAsync(It.Is<PoolWeekdaySchedule>(weekday => weekday.Day == DayOfWeek.Monday && weekday.IsClosed)), Times.Once);
        }

        [Fact]
        public async Task UpdateWeekdaysAsync_NotSevenDays_ThrowsArgumentException()
        {
            SavePoolWeekdaysRequest request = Week();
            request.Weekdays.RemoveAt(0);

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateWeekdaysAsync(request));

            Assert.Equal(PoolScheduleValidation.WeekdaysMessage, exception.Message);
        }

        [Fact]
        public async Task UpdateStandardAsync_LaterOpening_SavesTheNewStandard()
        {
            SavePoolStandardRequest request = new SavePoolStandardRequest() { OpensAt = new TimeOnly(10, 0), ClosesAt = new TimeOnly(20, 0), SlotMinutes = 60, Capacity = 50 };

            PoolChangeResponse result = await _sut.UpdateStandardAsync(request);

            Assert.True(result.Saved);
            _parkSettingsRepository.Verify(repository => repository.UpdateAsync(It.Is<ParkSettings>(settings =>
                settings.PoolOpensAt == new TimeOnly(10, 0) && settings.SwimSlotMinutes == 60 && settings.SwimSlotDefaultCapacity == 50)), Times.Once);
        }

        private static SavePoolExceptionRequest Closed(DateOnly date) => new SavePoolExceptionRequest()
        {
            StartDate = date,
            EndDate = date,
            IsClosed = true,
            Reason = "Onderhoud",
        };

        // Every weekday follows the standard.
        private static SavePoolWeekdaysRequest Week() => new SavePoolWeekdaysRequest()
        {
            Weekdays = Enum.GetValues<DayOfWeek>().Select(day => new SavePoolWeekdayRequest() { Day = day }).ToList(),
        };

        private SwimSlot StoreSlot(DateOnly date, TimeOnly start)
        {
            SwimSlot slot = new SwimSlot { Id = Guid.NewGuid(), Date = date, StartTime = start, EndTime = start.AddMinutes(90), Capacity = 80 };
            _storedSlots.Add(slot);
            return slot;
        }

        private SwimReservation StoreReservedSlot(DateOnly date, TimeOnly start)
        {
            SwimSlot slot = StoreSlot(date, start);
            Booking booking = TestData.CreateBooking(Today);
            SwimReservation reservation = new SwimReservation { Id = Guid.NewGuid(), SwimSlot = slot, SwimSlotId = slot.Id, Booking = booking, BookingId = booking.Id, NumberOfPeople = 2 };
            _swimReservationRepository.Setup(repository => repository.GetActiveBySlotIdsAsync(It.Is<List<Guid>>(ids => ids.Contains(slot.Id)))).ReturnsAsync([reservation]);
            return reservation;
        }
    }
}
