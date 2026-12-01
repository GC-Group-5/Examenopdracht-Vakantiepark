using Moq;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Services;
using Vakantiepark.Domain.Entities;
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
        private readonly Mock<IBookingRepository> _bookingRepository = new Mock<IBookingRepository>();
        private readonly Mock<IRepository<SwimReservation>> _swimReservationRepository = new Mock<IRepository<SwimReservation>>();
        private readonly Mock<IRepository<ParkSettings>> _parkSettingsRepository = new Mock<IRepository<ParkSettings>>();
        private readonly Mock<IEmailSender> _emailSender = new Mock<IEmailSender>();
        private ParkSettings _settings = TestData.CreateParkSettings();
        private readonly List<SwimSlot> _storedSlots = [];
        private readonly SwimSlotService _sut;

        public SwimSlotServiceTests()
        {
            _parkSettingsRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync(() => [_settings]);
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(It.IsAny<DateOnly>())).ReturnsAsync([]);
            _swimSlotRepository.Setup(repository => repository.GetByDateWithReservationsAsync(It.IsAny<DateOnly>()))
                .ReturnsAsync(() => _storedSlots);
            _swimSlotRepository.Setup(repository => repository.TryAddRangeAsync(It.IsAny<List<SwimSlot>>()))
                .Callback<List<SwimSlot>>(slots => _storedSlots.AddRange(slots))
                .ReturnsAsync(true);
            _emailSender.Setup(sender => sender.SendAsync(
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string>()))
                .Returns(Task.CompletedTask);

            _sut = new SwimSlotService(
                _swimSlotRepository.Object,
                _bookingRepository.Object,
                _swimReservationRepository.Object,
                _parkSettingsRepository.Object,
                new FixedTimeProvider(UtcNow),
                _emailSender.Object);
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

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, Today.AddDays(1));

            Assert.Equal(8, result.Count);
            Assert.Equal(new TimeOnly(9, 0), result[0].StartTime);
            Assert.Equal(new TimeOnly(10, 30), result[0].EndTime);
            Assert.Equal(new TimeOnly(21, 0), result[^1].EndTime);
            Assert.All(result, slot => Assert.Equal(80, slot.RemainingPlaces));
            Assert.All(result, slot => Assert.Equal(booking.NumberOfGuests, slot.MaxPeople));
            _swimSlotRepository.Verify(repository => repository.TryAddRangeAsync(It.Is<List<SwimSlot>>(slots => slots.Count == 8)), Times.Once);
        }

        [Fact]
        public async Task GetByDateAsync_PartyAlreadyReservedForTheDay_ShowsNoRemainingPeople()
        {
            Booking booking = SetBooking(x => x.NumberOfGuests = 4);
            DateOnly date = Today.AddDays(1);
            SwimSlot reservedSlot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = date,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(10, 30),
                Capacity = 80,
            };
            SwimSlot availableSlot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = date,
                StartTime = new TimeOnly(10, 30),
                EndTime = new TimeOnly(12, 0),
                Capacity = 80,
            };
            SwimReservation reservation = new SwimReservation
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                Booking = booking,
                SwimSlotId = reservedSlot.Id,
                SwimSlot = reservedSlot,
                NumberOfPeople = 4,
            };
            reservedSlot.Reservations.Add(reservation);
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(date)).ReturnsAsync([reservedSlot, availableSlot]);
            _swimSlotRepository.Setup(repository => repository.GetByDateWithReservationsAsync(date)).ReturnsAsync([reservedSlot, availableSlot]);

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, date);

            SwimSlotResponse availableResponse = Assert.Single(result, slot => slot.Id == availableSlot.Id);
            Assert.Equal(0, availableResponse.MaxPeople);
        }

        [Fact]
        public async Task GetByDateAsync_SlotsAlreadyStored_KeepsTheirOwnCapacity()
        {
            Booking booking = SetBooking();
            DateOnly date = Today.AddDays(1);
            SwimSlot stored = new SwimSlot { Date = date, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Capacity = 40 };
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(date)).ReturnsAsync([stored]);
            _swimSlotRepository.Setup(repository => repository.GetByDateWithReservationsAsync(date)).ReturnsAsync([stored]);

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, date);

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
            _swimSlotRepository.Setup(repository => repository.GetByDateWithReservationsAsync(date)).ReturnsAsync([stored]);

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, date);

            Assert.Equal(stored.Id, Assert.Single(result).Id);
        }

        [Fact]
        public async Task GetByDateAsync_Today_LeavesOutSlotsThatHaveStarted()
        {
            Booking booking = SetBooking();

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, Today);

            Assert.Equal(new TimeOnly(12, 0), result[0].StartTime);
            Assert.Equal(6, result.Count);
        }

        [Fact]
        public async Task GetByDateAsync_ArrivalDay_OnlySlotsFromTheArrivalTime()
        {
            Booking booking = SetBooking(x => x.ArrivalDate = Today.AddDays(1));

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, Today.AddDays(1));

            Assert.Equal(new TimeOnly(15, 0), result[0].StartTime);
        }

        [Fact]
        public async Task GetByDateAsync_DepartureDay_OnlySlotsEndingBeforeTheDepartureTime()
        {
            Booking booking = SetBooking(x => x.DepartureTime = new TimeOnly(11, 0));

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, booking.DepartureDate);

            Assert.Equal(new TimeOnly(10, 30), Assert.Single(result).EndTime);
        }

        [Fact]
        public async Task GetByDateAsync_CapacityZero_IsFull()
        {
            Booking booking = SetBooking();
            _settings = TestData.CreateParkSettings(x => x.SwimSlotDefaultCapacity = 0);

            List<SwimSlotResponse> result = await _sut.GetByDateAsync(booking.Id, Today.AddDays(1));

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

            List<DateOnly> result = await _sut.GetDaysAsync(booking.Id);

            Assert.Equal([Today, Today.AddDays(1), Today.AddDays(2)], result);
        }

        [Fact]
        public async Task GetDaysAsync_LastSlotOfTodayHasStarted_StartsTomorrow()
        {
            Booking booking = SetBooking();
            _settings = TestData.CreateParkSettings(x => x.PoolClosesAt = new TimeOnly(10, 30));

            List<DateOnly> result = await _sut.GetDaysAsync(booking.Id);

            Assert.Equal(Today.AddDays(1), result[0]);
        }

        [Fact]
        public async Task GetManagementByDateAsync_ReturnsOccupancyAndGuestDetails()
        {
            Booking booking = TestData.CreateBooking(Today);
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(10, 30),
                Capacity = 80,
                Reservations =
                [
                    new SwimReservation
                    {
                        BookingId = booking.Id,
                        NumberOfPeople = 3,
                        Booking = booking,
                    },
                ],
            };
            _swimSlotRepository.Setup(repository => repository.GetByDateAsync(slot.Date)).ReturnsAsync([slot]);
            _swimSlotRepository.Setup(repository => repository.GetByDateWithReservationsAsync(slot.Date)).ReturnsAsync([slot]);

            SwimManagementSlotResponse result = Assert.Single(await _sut.GetManagementByDateAsync(slot.Date));

            Assert.Equal(3, result.OccupiedPeople);
            Assert.Equal(80, result.Capacity);
            Assert.Equal("Jan Jansen", Assert.Single(result.Reservations).GuestName);
            Assert.Equal(slot.Reservations[0].Id, result.Reservations[0].Id);
            Assert.Equal(booking.Id, result.Reservations[0].BookingId);
            Assert.Equal(booking.BookingNumber, result.Reservations[0].BookingNumber);
            Assert.Equal(3, result.Reservations[0].NumberOfPeople);
        }

        [Fact]
        public async Task UpdateCapacityAsync_BelowOccupancy_ReturnsNumberOfGuestsOverCapacity()
        {
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(10, 30),
                Capacity = 80,
            };
            _swimSlotRepository.Setup(repository => repository.GetByIdAsync(slot.Id)).ReturnsAsync(slot);
            _swimSlotRepository.Setup(repository => repository.UpdateCapacityAsync(slot.Id, 40, "Onderhoud"))
                .ReturnsAsync(52);

            SwimManagementSlotResponse result = await _sut.UpdateCapacityAsync(slot.Id, new ChangeSwimSlotCapacityRequest
            {
                Capacity = 40,
                Reason = "  Onderhoud  ",
            });

            Assert.Equal(52, result.OccupiedPeople);
            Assert.Equal(12, result.GuestsOverCapacity);
            Assert.Equal("Onderhoud", result.CapacityChangeReason);
        }

        [Fact]
        public async Task UpdateCapacityAsync_ReasonMissing_ThrowsAndDoesNotSave()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateCapacityAsync(
                Guid.NewGuid(),
                new ChangeSwimSlotCapacityRequest { Capacity = 40, Reason = "  " }));

            Assert.Contains("reden", exception.Message);
            _swimSlotRepository.Verify(repository => repository.UpdateCapacityAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task ReserveAsync_CapacityReached_ThrowsAndDoesNotAddReservation()
        {
            Booking booking = SetBooking();
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(10, 30),
                Capacity = 2,
            };
            _swimSlotRepository.Setup(repository => repository.GetByIdAsync(slot.Id)).ReturnsAsync(slot);
            _swimSlotRepository.Setup(repository => repository.TryAddReservationAsync(It.IsAny<SwimReservation>()))
                .ReturnsAsync(SwimReservationAttempt.CapacityReached);

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(
                booking.Id,
                slot.Id,
                new CreateSwimReservationRequest { NumberOfPeople = 3 }));

            _swimSlotRepository.Verify(repository => repository.TryAddReservationAsync(It.IsAny<SwimReservation>()), Times.Once);
        }

        [Fact]
        public async Task ReserveAsync_DailyLimitReached_ExplainsPartySizeLimit()
        {
            Booking booking = SetBooking();
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(10, 30),
                Capacity = 80,
            };
            _swimSlotRepository.Setup(repository => repository.GetByIdAsync(slot.Id)).ReturnsAsync(slot);
            _swimSlotRepository.Setup(repository => repository.TryAddReservationAsync(It.IsAny<SwimReservation>()))
                .ReturnsAsync(SwimReservationAttempt.DailyLimitReached);

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ReserveAsync(
                booking.Id,
                slot.Id,
                new CreateSwimReservationRequest { NumberOfPeople = 2 }));

            Assert.Contains("op één dag", exception.Message);
        }

        [Fact]
        public async Task ReserveAsync_Created_SendsEmailWithDateAndTime()
        {
            Booking booking = SetBooking();
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(13, 30),
                EndTime = new TimeOnly(15, 0),
                Capacity = 80,
            };
            _swimSlotRepository.Setup(repository => repository.GetByIdAsync(slot.Id)).ReturnsAsync(slot);
            _swimSlotRepository.Setup(repository => repository.TryAddReservationAsync(It.IsAny<SwimReservation>()))
                .ReturnsAsync(SwimReservationAttempt.Created);

            await _sut.ReserveAsync(booking.Id, slot.Id, new CreateSwimReservationRequest { NumberOfPeople = 2 });

            _emailSender.Verify(sender => sender.SendAsync(
                booking.Email,
                $"Bevestiging zwembadreservering {booking.BookingNumber}",
                It.Is<string>(body => body.Contains("zaterdag 28 november 2026")
                    && body.Contains("13:30")
                    && body.Contains("15:00")),
                It.Is<string>(body => body.Contains("zaterdag 28 november 2026")
                    && body.Contains("13:30")
                    && body.Contains("15:00"))), Times.Once);
        }

        [Fact]
        public async Task CancelReservationAsync_GuestOwnsReservation_SoftDeletesItAndSendsCancellationEmail()
        {
            Booking booking = TestData.CreateBooking(Today);
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(13, 30),
                EndTime = new TimeOnly(15, 0),
            };
            SwimReservation reservation = new SwimReservation
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                NumberOfPeople = 2,
                Booking = booking,
                SwimSlot = slot,
            };
            _swimSlotRepository.Setup(repository => repository.GetReservationWithDetailsAsync(reservation.Id)).ReturnsAsync(reservation);
            _swimReservationRepository.Setup(repository => repository.DeleteAsync(reservation)).Returns(Task.CompletedTask);

            await _sut.CancelReservationAsync(reservation.Id, booking.Id);

            _swimReservationRepository.Verify(repository => repository.DeleteAsync(reservation), Times.Once);
            _emailSender.Verify(sender => sender.SendAsync(
                booking.Email,
                $"Annulering zwembadreservering {booking.BookingNumber}",
                It.Is<string>(body => body.Contains("zaterdag 28 november 2026")
                    && body.Contains("13:30")
                    && body.Contains("15:00")),
                It.Is<string>(body => body.Contains("zaterdag 28 november 2026")
                    && body.Contains("13:30")
                    && body.Contains("15:00"))), Times.Once);
        }

        [Fact]
        public async Task CancelReservationAsync_AdministratorCancelsReservation_SendsCancellationEmail()
        {
            Booking booking = TestData.CreateBooking(Today);
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = Today.AddDays(1),
                StartTime = new TimeOnly(13, 30),
                EndTime = new TimeOnly(15, 0),
            };
            SwimReservation reservation = new SwimReservation
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                NumberOfPeople = 1,
                Booking = booking,
                SwimSlot = slot,
            };
            _swimSlotRepository.Setup(repository => repository.GetReservationWithDetailsAsync(reservation.Id)).ReturnsAsync(reservation);
            _swimReservationRepository.Setup(repository => repository.DeleteAsync(reservation)).Returns(Task.CompletedTask);

            await _sut.CancelReservationAsync(reservation.Id, null);

            _swimReservationRepository.Verify(repository => repository.DeleteAsync(reservation), Times.Once);
            _emailSender.Verify(sender => sender.SendAsync(
                booking.Email,
                $"Annulering zwembadreservering {booking.BookingNumber}",
                It.IsAny<string>(),
                It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task CancelReservationAsync_GuestDoesNotOwnReservation_ReturnsNotFound()
        {
            SwimReservation reservation = new SwimReservation { Id = Guid.NewGuid(), BookingId = Guid.NewGuid() };
            _swimSlotRepository.Setup(repository => repository.GetReservationWithDetailsAsync(reservation.Id)).ReturnsAsync(reservation);

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.CancelReservationAsync(reservation.Id, Guid.NewGuid()));

            _swimReservationRepository.Verify(repository => repository.DeleteAsync(It.IsAny<SwimReservation>()), Times.Never);
            _emailSender.Verify(sender => sender.SendAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public void CreateSwimSlots_SlotWouldRunPastClosingTime_IsLeftOut()
        {
            ParkSettings settings = TestData.CreateParkSettings(x => x.PoolClosesAt = new TimeOnly(20, 0));

            List<SwimSlot> result = settings.CreateSwimSlots(Today);

            Assert.Equal(7, result.Count);
            Assert.Equal(new TimeOnly(19, 30), result[^1].EndTime);
        }
    }
}
