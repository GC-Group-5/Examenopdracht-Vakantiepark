using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Services;
using Vakantiepark.Application.Validations.Swimming;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Application.Settings;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Swimming;
using Xunit;

namespace Vakantiepark.UnitTests
{
    public class SwimSlotServiceTests
    {
        // November: the park runs on CET, so 10:00 UTC is 11:00 on the park.
        private static readonly DateTimeOffset UtcNow = new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);
        private static readonly DateOnly Today = new DateOnly(2026, 11, 27);

        private readonly Mock<ISwimSlotRepository> _swimSlotRepository = new Mock<ISwimSlotRepository>();
        private readonly Mock<ISwimReservationRepository> _swimReservationRepository = new Mock<ISwimReservationRepository>();
        private readonly Mock<IBookingRepository> _bookingRepository = new Mock<IBookingRepository>();
        private readonly Mock<IRepository<ParkSettings>> _parkSettingsRepository = new Mock<IRepository<ParkSettings>>();
        private readonly Mock<IRepository<PoolWeekdaySchedule>> _weekdayRepository = new Mock<IRepository<PoolWeekdaySchedule>>();
        private readonly Mock<IRepository<PoolScheduleException>> _exceptionRepository = new Mock<IRepository<PoolScheduleException>>();
        private List<PoolScheduleException> _exceptions = [];
        private readonly Mock<IEmailSender> _emailSender = new Mock<IEmailSender>();
        private ParkSettings _settings = TestData.CreateParkSettings();
        private readonly SwimSlotService _sut;

        public SwimSlotServiceTests()
        {
            _parkSettingsRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync(() => [_settings]);
            _weekdayRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync([]);
            _exceptionRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync(() => _exceptions);
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(It.IsAny<DateOnly>())).ReturnsAsync([]);
            _swimSlotRepository.Setup(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>())).ReturnsAsync(true);
            _swimReservationRepository.Setup(repository => repository.GetReservedPlacesBySlotAsync(It.IsAny<List<Guid>>())).ReturnsAsync(new Dictionary<Guid, int>());
            _swimReservationRepository.Setup(repository => repository.TryReserveAsync(It.IsAny<SwimReservation>(), It.IsAny<int>())).ReturnsAsync(SwimReservationResult.Reserved);

            _swimReservationRepository.Setup(repository => repository.GetBySlotIdsWithBookingAsync(It.IsAny<List<Guid>>())).ReturnsAsync([]);

            _sut = new SwimSlotService(
                _swimSlotRepository.Object,
                _swimReservationRepository.Object,
                _bookingRepository.Object,
                _parkSettingsRepository.Object,
                _weekdayRepository.Object,
                _exceptionRepository.Object,
                _emailSender.Object,
                new FrontendSettings { BaseUrl = "https://localhost:4200" },
                new FixedTimeProvider(UtcNow),
                NullLogger<SwimSlotService>.Instance);
        }

        // Staying from yesterday until three days from now, with the usual arrival and departure times.
        private Booking SetBooking(Action<Booking>? configure = null)
        {
            Booking booking = TestData.CreateBooking(Today, x =>
            {
                x.ArrivalDate = Today.AddDays(-1);
                x.DepartureDate = Today.AddDays(3);
                x.ArrivalTime = new TimeOnly(15, 0);
                x.DepartureTime = new TimeOnly(10, 0);
                configure?.Invoke(x);
            });
            _bookingRepository.Setup(repository => repository.GetByIdAsync(booking.Id)).ReturnsAsync(booking);
            return booking;
        }

        [Fact]
        public async Task GetByDateAsync_NoSlotsYet_StoresSlotsFromTheSettings()
        {
            Booking booking = SetBooking();

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, Today.AddDays(1))).Slots;

            Assert.Equal(8, result.Count);
            Assert.Equal(new TimeOnly(9, 0), result[0].StartTime);
            Assert.Equal(new TimeOnly(10, 30), result[0].EndTime);
            Assert.Equal(new TimeOnly(21, 0), result[^1].EndTime);
            Assert.All(result, slot => Assert.Equal(80, slot.RemainingPlaces));
            _swimSlotRepository.Verify(repository => repository.TryAddRangeAsync(It.Is<List<SwimSlot>>(slots => slots.Count == 8)), Times.Once);
        }

        [Fact]
        public async Task GetByDateAsync_SlotsAlreadyStored_KeepsTheirOwnCapacity()
        {
            Booking booking = SetBooking();
            DateOnly date = Today.AddDays(1);
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(date))
                .ReturnsAsync([new SwimSlot { Date = date, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Capacity = 40 }]);

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, date)).Slots;

            Assert.Equal(40, Assert.Single(result).Capacity);
            _swimSlotRepository.Verify(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>()), Times.Never);
        }

        [Fact]
        public async Task GetByDateAsync_OtherRequestStoredTheDayFirst_ReturnsTheStoredSlots()
        {
            Booking booking = SetBooking();
            DateOnly date = Today.AddDays(1);
            SwimSlot stored = new SwimSlot { Id = Guid.NewGuid(), Date = date, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Capacity = 80 };
            _swimSlotRepository.SetupSequence(repository => repository.GetByDateAsync(date))
                .ReturnsAsync([])
                .ReturnsAsync([stored]);
            _swimSlotRepository.Setup(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>())).ReturnsAsync(false);

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, date)).Slots;

            Assert.Equal(stored.Id, Assert.Single(result).Id);
        }

        [Fact]
        public async Task GetByDateAsync_Today_LeavesOutSlotsThatHaveStarted()
        {
            Booking booking = SetBooking();

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, Today)).Slots;

            Assert.Equal(new TimeOnly(12, 0), result[0].StartTime);
            Assert.Equal(6, result.Count);
        }

        [Fact]
        public async Task GetByDateAsync_ArrivalDay_OnlySlotsFromTheArrivalTime()
        {
            Booking booking = SetBooking(x => x.ArrivalDate = Today.AddDays(1));

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, Today.AddDays(1))).Slots;

            Assert.Equal(new TimeOnly(15, 0), result[0].StartTime);
        }

        [Fact]
        public async Task GetByDateAsync_DepartureDay_OnlySlotsEndingBeforeTheDepartureTime()
        {
            Booking booking = SetBooking(x => x.DepartureTime = new TimeOnly(11, 0));

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, booking.DepartureDate)).Slots;

            Assert.Equal(new TimeOnly(10, 30), Assert.Single(result).EndTime);
        }

        [Fact]
        public async Task GetByDateAsync_CapacityZero_IsFull()
        {
            Booking booking = SetBooking();
            _settings = TestData.CreateParkSettings(x => x.SwimSlotDefaultCapacity = 0);

            List<SwimSlotResponse> result = (await _sut.GetByDateAsync(booking.Id, Today.AddDays(1))).Slots;

            Assert.All(result, slot => Assert.True(slot.IsFull));
        }

        [Fact]
        public async Task GetByDateAsync_DateOutsideStay_ThrowsArgumentException()
        {
            Booking booking = SetBooking();

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.GetByDateAsync(booking.Id, booking.DepartureDate.AddDays(1)));

            Assert.Equal("Je kunt alleen zwemmomenten bekijken voor dagen tijdens je verblijf.", exception.Message);
            _swimSlotRepository.Verify(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>()), Times.Never);
        }

        [Fact]
        public async Task GetByDateAsync_DayOfTheStayInThePast_ThrowsArgumentException()
        {
            Booking booking = SetBooking();

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.GetByDateAsync(booking.Id, booking.ArrivalDate));

            Assert.Equal("Deze dag is al voorbij. Kies een andere dag.", exception.Message);
        }

        [Fact]
        public async Task GetByDateAsync_CancelledBooking_ThrowsKeyNotFoundException()
        {
            Guid cancelledBookingId = Guid.NewGuid();

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.GetByDateAsync(cancelledBookingId, Today));
        }

        [Fact]
        public async Task GetDaysAsync_StayInProgress_FromTodayAndWithoutDepartureDay()
        {
            Booking booking = SetBooking();

            List<SwimDayOptionResponse> result = await _sut.GetDaysAsync(booking.Id);

            Assert.Equal([Today, Today.AddDays(1), Today.AddDays(2)], result.Select(day => day.Date).ToList());
        }

        [Fact]
        public async Task GetDaysAsync_LastSlotOfTodayHasStarted_StartsTomorrow()
        {
            Booking booking = SetBooking();
            _settings = TestData.CreateParkSettings(x => x.PoolClosesAt = new TimeOnly(10, 30));

            List<SwimDayOptionResponse> result = await _sut.GetDaysAsync(booking.Id);

            Assert.Equal(Today.AddDays(1), result[0].Date);
        }

        [Fact]
        public void CreateSwimSlots_SlotWouldRunPastClosingTime_IsLeftOut()
        {
            ParkSettings settings = TestData.CreateParkSettings(x => x.PoolClosesAt = new TimeOnly(20, 0));

            List<SwimSlot> result = PoolRules.From(settings, [], []).CreateSwimSlots(Today);

            Assert.Equal(7, result.Count);
            Assert.Equal(new TimeOnly(19, 30), result[^1].EndTime);
        }

        [Fact]
        public async Task GetDaysAsync_PoolClosedTomorrow_ListsTheDayAsClosed()
        {
            Booking booking = SetBooking();
            _exceptions = [new PoolScheduleException() { StartDate = Today.AddDays(1), EndDate = Today.AddDays(1), IsClosed = true, Reason = "Onderhoud" }];

            List<SwimDayOptionResponse> result = await _sut.GetDaysAsync(booking.Id);

            Assert.False(result.Single(day => day.Date == Today).IsClosed);
            Assert.True(result.Single(day => day.Date == Today.AddDays(1)).IsClosed);
        }

        [Fact]
        public async Task GetByDateAsync_PoolClosed_IsClosedWithReasonAndStoresNoSlots()
        {
            Booking booking = SetBooking();
            _exceptions = [new PoolScheduleException() { StartDate = Today.AddDays(1), EndDate = Today.AddDays(1), IsClosed = true, Reason = "Onderhoud" }];

            SwimDayResponse result = await _sut.GetByDateAsync(booking.Id, Today.AddDays(1));

            Assert.True(result.IsClosed);
            Assert.Equal("Onderhoud", result.ClosedReason);
            Assert.Empty(result.Slots);
            _swimSlotRepository.Verify(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>()), Times.Never);
        }

        // ---------- US-23: reserving ----------

        [Fact]
        public async Task GetByDateAsync_SomePlacesReserved_ShowsWhatIsLeft()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(Today.AddDays(1));
            _swimReservationRepository.Setup(repository => repository.GetReservedPlacesBySlotAsync(It.IsAny<List<Guid>>()))
                .ReturnsAsync(new Dictionary<Guid, int>() { [slot.Id] = 75 });
            _swimReservationRepository.Setup(repository => repository.GetReservedPlacesForBookingOnAsync(booking.Id, slot.Date)).ReturnsAsync(3);

            SwimDayResponse day = await _sut.GetByDateAsync(booking.Id, slot.Date);

            Assert.Equal(5, Assert.Single(day.Slots).RemainingPlaces);
            Assert.Equal(1, day.PlacesLeftForBooking);
        }

        [Fact]
        public async Task GetByDateAsync_AllPlacesReserved_IsFull()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(Today.AddDays(1));
            _swimReservationRepository.Setup(repository => repository.GetReservedPlacesBySlotAsync(It.IsAny<List<Guid>>()))
                .ReturnsAsync(new Dictionary<Guid, int>() { [slot.Id] = 80 });

            SwimDayResponse day = await _sut.GetByDateAsync(booking.Id, slot.Date);

            SwimSlotResponse response = Assert.Single(day.Slots);
            Assert.True(response.IsFull);
            Assert.Equal(0, response.RemainingPlaces);
        }

        [Fact]
        public async Task ReserveAsync_ValidRequest_SavesTheReservationForTheOwnBooking()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(Today.AddDays(1));

            await _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 2 });

            _swimReservationRepository.Verify(repository => repository.TryReserveAsync(
                It.Is<SwimReservation>(reservation => reservation.BookingId == booking.Id && reservation.SwimSlotId == slot.Id && reservation.NumberOfPeople == 2),
                booking.NumberOfGuests), Times.Once);
        }

        [Fact]
        public async Task ReserveAsync_MorePeopleThanOnTheBooking_ThrowsArgumentExceptionAndSavesNothing()
        {
            Booking booking = SetBooking(x => x.NumberOfGuests = 4);
            SwimSlot slot = StoreSlot(Today.AddDays(1));

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 5 }));

            VerifyNothingReserved();
        }

        [Fact]
        public async Task ReserveAsync_NoPeople_ThrowsArgumentExceptionAndSavesNothing()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(Today.AddDays(1));

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 0 }));

            VerifyNothingReserved();
        }

        [Fact]
        public async Task ReserveAsync_SlotAfterTheStay_ThrowsArgumentExceptionAndSavesNothing()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(booking.DepartureDate.AddDays(1));

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 1 }));

            Assert.Equal(CreateSwimReservationRequestValidation.NotDuringStayMessage, exception.Message);
            VerifyNothingReserved();
        }

        [Fact]
        public async Task ReserveAsync_SlotAlreadyStarted_ThrowsArgumentExceptionAndSavesNothing()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(Today, new TimeOnly(10, 30));

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 1 }));

            Assert.Equal(CreateSwimReservationRequestValidation.NotDuringStayMessage, exception.Message);
            VerifyNothingReserved();
        }

        [Fact]
        public async Task ReserveAsync_SlotFull_ThrowsArgumentException()
        {
            Booking booking = SetBooking();
            SwimSlot slot = StoreSlot(Today.AddDays(1));
            _swimReservationRepository.Setup(repository => repository.TryReserveAsync(It.IsAny<SwimReservation>(), It.IsAny<int>())).ReturnsAsync(SwimReservationResult.SlotFull);

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 2 }));

            Assert.Equal(SwimSlotService.SlotFullMessage, exception.Message);
        }

        [Fact]
        public async Task ReserveAsync_DailyLimitReached_ThrowsArgumentException()
        {
            Booking booking = SetBooking(x => x.NumberOfGuests = 4);
            SwimSlot slot = StoreSlot(Today.AddDays(1));
            _swimReservationRepository.Setup(repository => repository.TryReserveAsync(It.IsAny<SwimReservation>(), It.IsAny<int>())).ReturnsAsync(SwimReservationResult.DailyLimitReached);

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest() { NumberOfPeople = 2 }));

            Assert.Contains("4 plekken", exception.Message);
        }

        [Fact]
        public async Task ReserveAsync_UnknownSlot_ThrowsKeyNotFoundException()
        {
            Booking booking = SetBooking();

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.ReserveAsync(booking.Id, Guid.NewGuid(), new CreateSwimReservationRequest() { NumberOfPeople = 1 }));
        }

        // US-25: staff overview, capacity and cancelling.

        [Fact]
        public async Task GetManagementByDateAsync_SlotWithReservations_ShowsOccupancyAndGuestsInOrder()
        {
            DateOnly date = Today.AddDays(1);
            SwimSlot afternoon = StoreSlot(date, new TimeOnly(16, 30));
            SwimSlot morning = new SwimSlot { Id = Guid.NewGuid(), Date = date, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Capacity = 80 };
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(date)).ReturnsAsync([afternoon, morning]);
            _swimReservationRepository.Setup(repository => repository.GetBySlotIdsWithBookingAsync(It.IsAny<List<Guid>>()))
                .ReturnsAsync([Reservation(afternoon, "Anna de Boer", 3), Reservation(afternoon, "Bas Jansen", 2)]);

            List<SwimManagementSlotResponse> result = await _sut.GetManagementByDateAsync(date);

            Assert.Equal(new TimeOnly(9, 0), result[0].StartTime);
            SwimManagementSlotResponse slot = result[1];
            Assert.Equal(5, slot.ReservedPlaces);
            Assert.Equal(0, slot.PlacesOverCapacity);
            Assert.Equal(["Anna de Boer", "Bas Jansen"], slot.Reservations.Select(reservation => reservation.GuestName));
            Assert.Equal(0, result[0].ReservedPlaces);
        }

        [Fact]
        public async Task GetManagementByDateAsync_CapacityLoweredBelowReserved_ShowsPlacesOverCapacity()
        {
            SwimSlot slot = StoreSlot(Today.AddDays(1));
            slot.Capacity = 4;
            _swimReservationRepository.Setup(repository => repository.GetBySlotIdsWithBookingAsync(It.IsAny<List<Guid>>()))
                .ReturnsAsync([Reservation(slot, "Anna de Boer", 6)]);

            SwimManagementSlotResponse result = Assert.Single(await _sut.GetManagementByDateAsync(slot.Date));

            Assert.Equal(2, result.PlacesOverCapacity);
        }

        [Fact]
        public async Task GetManagementByDateAsync_Today_MarksStartedSlots()
        {
            StoreSlot(Today, new TimeOnly(9, 0));

            SwimManagementSlotResponse result = Assert.Single(await _sut.GetManagementByDateAsync(Today));

            Assert.True(result.HasStarted);
        }

        [Fact]
        public async Task GetManagementByDateAsync_MoreThanAYearAhead_ThrowsAndStoresNothing()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.GetManagementByDateAsync(Today.AddDays(SwimDateValidation.ManagementDaysAhead + 1)));

            _swimSlotRepository.Verify(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>()), Times.Never);
        }

        [Fact]
        public async Task UpdateCapacityAsync_ValidChange_SavesCapacityAndTrimmedReason()
        {
            SwimSlot slot = StoreSlot(Today.AddDays(1));

            SwimManagementSlotResponse result = await _sut.UpdateCapacityAsync(slot.Id, new ChangeSwimSlotCapacityRequest() { Capacity = 40, Reason = " Onderhoud glijbaan " });

            Assert.Equal(40, result.Capacity);
            Assert.Equal("Onderhoud glijbaan", result.CapacityChangeReason);
            _swimSlotRepository.Verify(repository => repository.UpdateAsync(It.Is<SwimSlot>(saved => saved.Capacity == 40 && saved.CapacityChangeReason == "Onderhoud glijbaan")), Times.Once);
        }

        [Fact]
        public async Task UpdateCapacityAsync_BelowReserved_IsAllowedAndShowsPlacesOverCapacity()
        {
            SwimSlot slot = StoreSlot(Today.AddDays(1));
            _swimReservationRepository.Setup(repository => repository.GetBySlotIdsWithBookingAsync(It.IsAny<List<Guid>>()))
                .ReturnsAsync([Reservation(slot, "Anna de Boer", 10)]);

            SwimManagementSlotResponse result = await _sut.UpdateCapacityAsync(slot.Id, new ChangeSwimSlotCapacityRequest() { Capacity = 6, Reason = "Personeelstekort" });

            Assert.Equal(4, result.PlacesOverCapacity);
        }

        [Theory]
        [InlineData(10, "")]
        [InlineData(10, "   ")]
        [InlineData(-1, "Onderhoud")]
        [InlineData(ChangeSwimSlotCapacityRequest.MaximumCapacity + 1, "Onderhoud")]
        public async Task UpdateCapacityAsync_InvalidRequest_ThrowsAndDoesNotSave(int capacity, string reason)
        {
            SwimSlot slot = StoreSlot(Today.AddDays(1));

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateCapacityAsync(slot.Id, new ChangeSwimSlotCapacityRequest() { Capacity = capacity, Reason = reason }));

            _swimSlotRepository.Verify(repository => repository.UpdateAsync(It.IsAny<SwimSlot>()), Times.Never);
        }

        [Fact]
        public async Task UpdateCapacityAsync_SlotHasStarted_ThrowsAndDoesNotSave()
        {
            SwimSlot slot = StoreSlot(Today, new TimeOnly(10, 30));

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateCapacityAsync(slot.Id, new ChangeSwimSlotCapacityRequest() { Capacity = 10, Reason = "Onderhoud" }));

            Assert.Equal(ChangeSwimSlotCapacityRequestValidation.StartedMessage, exception.Message);
            _swimSlotRepository.Verify(repository => repository.UpdateAsync(It.IsAny<SwimSlot>()), Times.Never);
        }

        [Fact]
        public async Task UpdateCapacityAsync_UnknownSlot_ThrowsKeyNotFoundException()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.UpdateCapacityAsync(Guid.NewGuid(), new ChangeSwimSlotCapacityRequest() { Capacity = 10, Reason = "Onderhoud" }));
        }

        [Fact]
        public async Task CancelReservationAsync_Reservation_CancelsAndEmailsTheGuest()
        {
            SwimReservation reservation = Reservation(StoreSlot(Today.AddDays(1)), "Anna de Boer", 2);
            _swimReservationRepository.Setup(repository => repository.GetByIdWithDetailsAsync(reservation.Id)).ReturnsAsync(reservation);

            await _sut.CancelReservationAsync(reservation.Id);

            _swimReservationRepository.Verify(repository => repository.CancelAsync(reservation), Times.Once);
            _emailSender.Verify(sender => sender.SendAsync(reservation.Booking.Email, "Je zwemmoment is geannuleerd", It.Is<string>(html => html.Contains("2 personen")), It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task CancelReservationAsync_MailServerDown_StaysCancelled()
        {
            SwimReservation reservation = Reservation(StoreSlot(Today.AddDays(1)), "Anna de Boer", 2);
            _swimReservationRepository.Setup(repository => repository.GetByIdWithDetailsAsync(reservation.Id)).ReturnsAsync(reservation);
            _emailSender.Setup(sender => sender.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ThrowsAsync(new InvalidOperationException());

            await _sut.CancelReservationAsync(reservation.Id);

            _swimReservationRepository.Verify(repository => repository.CancelAsync(reservation), Times.Once);
        }

        [Fact]
        public async Task CancelReservationAsync_UnknownOrAlreadyCancelled_ThrowsKeyNotFoundException()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.CancelReservationAsync(Guid.NewGuid()));

            _swimReservationRepository.Verify(repository => repository.CancelAsync(It.IsAny<SwimReservation>()), Times.Never);
        }

        private static SwimReservation Reservation(SwimSlot slot, string guestName, int numberOfPeople)
        {
            Booking booking = TestData.CreateBooking(Today, x => x.Name = guestName);
            return new SwimReservation { Id = Guid.NewGuid(), SwimSlotId = slot.Id, SwimSlot = slot, BookingId = booking.Id, Booking = booking, NumberOfPeople = numberOfPeople };
        }

        // A stored slot of 80 places; GetByIdAsync and GetByDateAsync both find it.
        private SwimSlot StoreSlot(DateOnly date, TimeOnly? startTime = null)
        {
            TimeOnly start = startTime ?? new TimeOnly(16, 30);
            SwimSlot slot = new SwimSlot { Id = Guid.NewGuid(), Date = date, StartTime = start, EndTime = start.AddMinutes(90), Capacity = 80 };
            _swimSlotRepository.Setup(repository => repository.GetByIdAsync(slot.Id)).ReturnsAsync(slot);
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(date)).ReturnsAsync([slot]);
            return slot;
        }

        private void VerifyNothingReserved()
            => _swimReservationRepository.Verify(repository => repository.TryReserveAsync(It.IsAny<SwimReservation>(), It.IsAny<int>()), Times.Never);
    }
}
