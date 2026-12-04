using Moq;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Services;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Domain.Paging;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-26: the demo data shows every situation and never contains a double booking.
    public class DemoDataServiceTests
    {
        private const int UnitCount = 40;
        private static readonly DateOnly Today = new DateOnly(2026, 12, 2);

        private readonly Mock<IAccommodationUnitRepository> _unitRepository = new Mock<IAccommodationUnitRepository>();
        private readonly Mock<IBookingRepository> _bookingRepository = new Mock<IBookingRepository>();
        private readonly Mock<IRepository<Season>> _seasonRepository = new Mock<IRepository<Season>>();
        private readonly Mock<IRepository<AccommodationTypePrice>> _priceRepository = new Mock<IRepository<AccommodationTypePrice>>();
        private readonly Mock<IRepository<TouristTaxRate>> _taxRepository = new Mock<IRepository<TouristTaxRate>>();
        private readonly Mock<IRepository<PetFeeRate>> _petFeeRepository = new Mock<IRepository<PetFeeRate>>();
        private readonly Mock<IRepository<ParkSettings>> _settingsRepository = new Mock<IRepository<ParkSettings>>();
        private readonly Mock<IRepository<MaintenancePeriod>> _maintenanceRepository = new Mock<IRepository<MaintenancePeriod>>();
        private readonly Mock<IUserRepository> _userRepository = new Mock<IUserRepository>();
        private readonly Mock<ICleaningRepository> _cleaningRepository = new Mock<ICleaningRepository>();
        private readonly Mock<ISwimSlotRepository> _swimSlotRepository = new Mock<ISwimSlotRepository>();
        private readonly Mock<ISwimReservationRepository> _swimReservationRepository = new Mock<ISwimReservationRepository>();
        private readonly Mock<IRepository<PoolWeekdaySchedule>> _weekdayRepository = new Mock<IRepository<PoolWeekdaySchedule>>();
        private readonly Mock<IRepository<PoolScheduleException>> _exceptionRepository = new Mock<IRepository<PoolScheduleException>>();
        private readonly Mock<IBookingNumberGenerator> _bookingNumberGenerator = new Mock<IBookingNumberGenerator>();
        // Small swim blocks, so a park of 40 units always has enough guests to fill one.
        private readonly ParkSettings _settings = TestData.CreateParkSettings(x => x.SwimSlotDefaultCapacity = 20);
        private readonly List<Season> _seasons =
        [
            TestData.CreateSeason(x => { x.Name = "Kerstvakantie"; x.StartDate = new DateOnly(2026, 12, 19); x.EndDate = new DateOnly(2027, 1, 3); }),
            TestData.CreateSeason(x => { x.Name = "Zomervakantie"; x.StartDate = new DateOnly(2027, 7, 3); x.EndDate = new DateOnly(2027, 8, 29); x.IsHighSeason = true; }),
        ];
        private readonly List<Accommodation> _units;
        private readonly Dictionary<DateOnly, List<SwimSlot>> _swimSlots = [];
        private readonly List<Booking> _addedBookings = [];
        private readonly List<MaintenancePeriod> _addedMaintenance = [];
        private readonly List<Cleaning> _addedCleanings = [];
        private readonly List<SwimReservation> _addedReservations = [];
        private List<Booking> _existingBookings = [];
        private readonly DemoDataService _sut;

        public DemoDataServiceTests()
        {
            AccommodationType type = TestData.CreateAccommodationType(x => { x.DefaultPricePerNight = 100m; x.CleaningFee = 75m; });
            _units = Enumerable.Range(1, UnitCount)
                .Select(number => TestData.CreateAccommodation($"B-{number:00}", configure: x => { x.Type = type; x.TypeId = type.Id; }))
                .ToList();
            List<User> staff =
            [
                TestData.CreateUser(),
                TestData.CreateUser(x => { x.Role = UserRole.Schoonmaker; x.Email = "schoonmaker@dropuut.example"; }),
            ];
            int bookingNumber = 0;

            _unitRepository.Setup(x => x.GetAllWithDetailsAsync()).ReturnsAsync(_units);
            _seasonRepository.Setup(x => x.GetAllAsync()).ReturnsAsync(_seasons);
            _priceRepository.Setup(x => x.GetAllAsync()).ReturnsAsync([]);
            _taxRepository.Setup(x => x.GetAllAsync()).ReturnsAsync([new TouristTaxRate() { ValidFrom = new DateOnly(2026, 1, 1), AmountPerPersonPerNight = 2.5m }]);
            _petFeeRepository.Setup(x => x.GetAllAsync()).ReturnsAsync([new PetFeeRate() { ValidFrom = new DateOnly(2026, 1, 1), AmountPerPetPerNight = 5m }]);
            _settingsRepository.Setup(x => x.GetAllAsync()).ReturnsAsync([_settings]);
            _weekdayRepository.Setup(x => x.GetAllAsync()).ReturnsAsync([]);
            _exceptionRepository.Setup(x => x.GetAllAsync()).ReturnsAsync([]);
            _userRepository.Setup(x => x.GetPageAsync(It.IsAny<int>(), It.IsAny<int>())).ReturnsAsync(() => new PagedResult<User>() { Items = staff, TotalCount = staff.Count });
            _bookingRepository.Setup(x => x.GetInPeriodAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>())).ReturnsAsync(() => _existingBookings);
            _bookingRepository.Setup(x => x.AddRangeAsync(It.IsAny<List<Booking>>())).Callback((List<Booking> bookings) => _addedBookings.AddRange(bookings));
            _maintenanceRepository.Setup(x => x.AddRangeAsync(It.IsAny<List<MaintenancePeriod>>())).Callback((List<MaintenancePeriod> periods) => _addedMaintenance.AddRange(periods));
            _cleaningRepository.Setup(x => x.AddRangeAsync(It.IsAny<List<Cleaning>>())).Callback((List<Cleaning> cleanings) => _addedCleanings.AddRange(cleanings));
            _swimReservationRepository.Setup(x => x.AddRangeAsync(It.IsAny<List<SwimReservation>>())).Callback((List<SwimReservation> reservations) => _addedReservations.AddRange(reservations));
            _swimReservationRepository.Setup(x => x.GetReservedPlacesBySlotAsync(It.IsAny<List<Guid>>())).ReturnsAsync([]);
            _swimSlotRepository.Setup(x => x.GetByDateAsync(It.IsAny<DateOnly>())).ReturnsAsync((DateOnly date) => _swimSlots.GetValueOrDefault(date) ?? []);
            _swimSlotRepository.Setup(x => x.TryAddRangeAsync(It.IsAny<List<SwimSlot>>()))
                .Callback((List<SwimSlot> slots) => _swimSlots[slots[0].Date] = slots.Select(slot => { slot.Id = Guid.NewGuid(); return slot; }).ToList())
                .ReturnsAsync(true);
            _bookingNumberGenerator.Setup(x => x.Generate()).Returns(() => $"DEMO{++bookingNumber:0000}");

            // 07:00 in the park, so no swim block of today has started yet.
            FixedTimeProvider timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 2, 6, 0, 0, TimeSpan.Zero));
            _sut = new DemoDataService(
                _unitRepository.Object, _bookingRepository.Object, _seasonRepository.Object, _priceRepository.Object, _taxRepository.Object, _petFeeRepository.Object,
                _settingsRepository.Object, _maintenanceRepository.Object, _userRepository.Object, _cleaningRepository.Object,
                _swimSlotRepository.Object, _swimReservationRepository.Object, _weekdayRepository.Object, _exceptionRepository.Object, _bookingNumberGenerator.Object, timeProvider);
        }

        private List<Booking> ActiveBookings()
            => _addedBookings.Where(booking => booking.DeletedAt is null).ToList();

        private static bool Overlap(Booking booking, DateOnly start, DateOnly end)
            => booking.ArrivalDate < end && booking.DepartureDate > start;

        [Fact]
        public async Task SeedAsync_DemoBookingsAlreadyThere_AddsNothing()
        {
            _bookingRepository.Setup(x => x.HasAnyWithEmailDomainIncludingDeletedAsync(DemoDataService.EmailDomain)).ReturnsAsync(true);

            await _sut.SeedAsync();

            _bookingRepository.Verify(x => x.AddRangeAsync(It.IsAny<List<Booking>>()), Times.Never);
            _swimReservationRepository.Verify(x => x.AddRangeAsync(It.IsAny<List<SwimReservation>>()), Times.Never);
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_NoTwoActiveBookingsOfAUnitOverlap()
        {
            await _sut.SeedAsync();

            List<Booking> active = ActiveBookings();
            Assert.NotEmpty(active);
            Assert.All(active, booking => Assert.DoesNotContain(active, other =>
                other.Id != booking.Id && other.AccommodationUnitId == booking.AccommodationUnitId && Overlap(other, booking.ArrivalDate, booking.DepartureDate)));
        }

        [Fact]
        public async Task SeedAsync_BookingMadeByHand_IsLeftFree()
        {
            Booking byHand = TestData.CreateBooking(Today, x => { x.AccommodationUnitId = _units[0].Id; x.ArrivalDate = Today.AddDays(-2); x.DepartureDate = Today.AddDays(12); });
            _existingBookings = [byHand];

            await _sut.SeedAsync();

            Assert.DoesNotContain(ActiveBookings(), booking => booking.AccommodationUnitId == byHand.AccommodationUnitId && Overlap(booking, byHand.ArrivalDate, byHand.DepartureDate));
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_HasBookingsInEveryStatus()
        {
            await _sut.SeedAsync();

            Assert.Contains(_addedBookings, booking => booking.Status == BookingState.AwaitingDeposit && booking.DepositDueDate >= Today);
            Assert.Contains(_addedBookings, booking => DepositPolicy.IsLate(booking, Today));
            Assert.Contains(_addedBookings, booking => booking.Status == BookingState.Confirmed);
            Assert.Contains(_addedBookings, booking => booking.Status == BookingState.CheckedIn);
            Assert.Contains(_addedBookings, booking => booking.Status == BookingState.CheckedOut);
            Assert.Contains(_addedBookings, booking => booking.Status == BookingState.Cancelled && booking.DeletedAt is not null && booking.CancellationFee is not null);
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_HasArrivalsDeparturesChildrenAndEveryCancellationTerm()
        {
            await _sut.SeedAsync();

            List<Booking> active = ActiveBookings();
            Assert.Contains(active, booking => booking.ArrivalDate == Today);
            Assert.Contains(active, booking => booking.DepartureDate == Today);
            Assert.Contains(active, booking => booking.NumberOfChildrenUnder12 > 0);
            Assert.Contains(active, booking => booking.ArrivalDate > Today && booking.ArrivalDate <= Today.AddDays(_settings.NoRefundDaysBeforeArrival));
            Assert.Contains(active, booking => booking.ArrivalDate > Today.AddDays(_settings.NoRefundDaysBeforeArrival) && booking.ArrivalDate <= Today.AddDays(_settings.FreeCancellationDaysBeforeArrival));
            Assert.Contains(active, booking => booking.ArrivalDate > Today.AddDays(_settings.FreeCancellationDaysBeforeArrival));
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_EveryStayFollowsTheStayRulesAndThePriceRules()
        {
            await _sut.SeedAsync();

            Assert.All(_addedBookings, booking =>
            {
                Assert.Null(StayLengthRule.GetMessage(_seasons, _settings, booking.ArrivalDate, booking.DepartureDate));
                Assert.True(DateOnly.FromDateTime(booking.CreatedAt) <= Today && DateOnly.FromDateTime(booking.CreatedAt) <= booking.ArrivalDate);
                Assert.Equal(DateTimeKind.Utc, booking.CreatedAt.Kind);
                Assert.Equal(booking.AccommodationPrice + booking.CleaningFee + booking.PetCleaningFee + booking.PetFee + booking.TouristTax, booking.TotalPrice);
                Assert.Equal(Math.Round(booking.TotalPrice * _settings.DepositPercentage / 100m, 2, MidpointRounding.AwayFromZero), booking.Deposit);
            });
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_CheckedOutStaysArePaidAndCleaned()
        {
            await _sut.SeedAsync();

            List<Booking> checkedOut = _addedBookings.Where(booking => booking.Status == BookingState.CheckedOut && booking.DepartureDate < Today).ToList();
            Assert.NotEmpty(checkedOut);
            Assert.All(checkedOut, booking =>
            {
                Assert.True(booking.KeysReturned);
                Assert.Equal(booking.TotalPrice, booking.Payments.Where(payment => payment.Kind != PaymentKind.SecurityDeposit).Sum(payment => payment.Amount));
                Assert.Contains(_addedCleanings, cleaning => cleaning.BookingId == booking.Id && cleaning.Status == CleaningStatus.Clean);
            });
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_MaintenanceNowAndOneOverlappingAComingBooking()
        {
            await _sut.SeedAsync();

            Assert.Contains(_addedMaintenance, period => period.StartDate <= Today && period.EndDate >= Today);
            Assert.Contains(_addedMaintenance, period => period.StartDate > Today
                && ActiveBookings().Any(booking => booking.AccommodationUnitId == period.AccommodationUnitId && Overlap(booking, period.StartDate, period.EndDate.AddDays(1))));
        }

        [Fact]
        public async Task SeedAsync_EmptyPark_OneSwimBlockADayIsFullAndNoBookingReservesMoreThanItsGuests()
        {
            await _sut.SeedAsync();

            foreach (List<SwimSlot> slots in _swimSlots.Values)
            {
                Assert.Contains(slots, slot => _addedReservations.Where(reservation => reservation.SwimSlotId == slot.Id).Sum(reservation => reservation.NumberOfPeople) == slot.Capacity);
                Assert.All(slots, slot => Assert.True(_addedReservations.Where(reservation => reservation.SwimSlotId == slot.Id).Sum(reservation => reservation.NumberOfPeople) <= slot.Capacity));

                List<Guid> slotIds = slots.Select(slot => slot.Id).ToList();
                Assert.All(_addedReservations.Where(reservation => slotIds.Contains(reservation.SwimSlotId)).GroupBy(reservation => reservation.BookingId), day =>
                    Assert.True(day.Sum(reservation => reservation.NumberOfPeople) <= _addedBookings.Single(booking => booking.Id == day.Key).NumberOfGuests));
            }
        }

        [Fact]
        public async Task SeedAsync_NoMedewerkerAccount_ThrowsInvalidOperationExceptionAndAddsNothing()
        {
            _userRepository.Setup(x => x.GetPageAsync(It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync(new PagedResult<User>() { Items = [TestData.CreateUser(x => x.Role = UserRole.Beheerder)] });

            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.SeedAsync());

            _bookingRepository.Verify(x => x.AddRangeAsync(It.IsAny<List<Booking>>()), Times.Never);
        }
    }
}
