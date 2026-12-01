using Moq;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Services;
using Vakantiepark.Application.Validations.Reservations;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Booking;
using Vakantiepark.Shared.DTOs.Reservations;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-48: reception checks a guest in and fills in the fellow travellers.
    public class CheckInServiceTests
    {
        private static readonly DateOnly Today = new DateOnly(2027, 7, 10);
        private const decimal TotalPrice = 817m;
        private const decimal SecurityDeposit = 250m;

        private readonly Mock<IBookingRepository> _bookingRepository = new Mock<IBookingRepository>();
        private readonly Mock<ICleaningRepository> _cleaningRepository = new Mock<ICleaningRepository>();
        private readonly CheckInService _sut;
        private readonly Guid _staffUserId = Guid.NewGuid();
        private readonly Booking _booking;

        public CheckInServiceTests()
        {
            _booking = TestData.CreateBooking(Today, booking =>
            {
                booking.ArrivalDate = Today;
                booking.DepartureDate = Today.AddDays(7);
                booking.NumberOfGuests = 2;
                booking.TotalPrice = TotalPrice;
                booking.Deposit = 163.40m;
                booking.SecurityDeposit = SecurityDeposit;
                booking.Status = BookingState.Confirmed;
                booking.Guests =
                [
                    new BookingGuest() { Name = "Jan Jansen", BirthDate = new DateOnly(1980, 1, 1), IsMainBooker = true },
                    new BookingGuest() { Name = "Els Jansen", BirthDate = new DateOnly(1982, 5, 5) },
                ];
                booking.Payments =
                [
                    new Payment() { Kind = PaymentKind.Deposit, Amount = 163.40m },
                    new Payment() { Kind = PaymentKind.Remainder, Amount = TotalPrice - 163.40m },
                    new Payment() { Kind = PaymentKind.SecurityDeposit, Amount = SecurityDeposit },
                ];
            });
            _bookingRepository.Setup(x => x.GetByIdWithDetailsAsync(_booking.Id)).ReturnsAsync(_booking);

            _sut = new CheckInService(_bookingRepository.Object, _cleaningRepository.Object, new FixedTimeProvider(new DateTimeOffset(2027, 7, 10, 14, 0, 0, TimeSpan.Zero)));
        }

        [Fact]
        public async Task CheckInAsync_EverythingReady_ChecksInAndLogsIt()
        {
            await _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest(), _staffUserId);

            Assert.Equal(BookingState.CheckedIn, _booking.Status);
            BookingChange change = Assert.Single(_booking.Changes);
            Assert.Equal("Ingecheckt.", change.Description);
            Assert.Equal(_staffUserId, change.UserId);
            _bookingRepository.Verify(x => x.CheckInAsync(_booking), Times.Once);
        }

        [Fact]
        public async Task CheckInAsync_BeforeArrivalDate_ThrowsAndDoesNotSave()
        {
            _booking.ArrivalDate = Today.AddDays(1);

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest(), _staffUserId));

            Assert.Equal(BookingState.Confirmed, _booking.Status);
            _bookingRepository.Verify(x => x.CheckInAsync(It.IsAny<Booking>()), Times.Never);
        }

        [Fact]
        public async Task CheckInAsync_OnDepartureDay_ThrowsArgumentException()
        {
            _booking.ArrivalDate = Today.AddDays(-3);
            _booking.DepartureDate = Today;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest(), _staffUserId));

            Assert.Equal(StaffCheckInRequestValidation.StayOverMessage, exception.Message);
        }

        [Fact]
        public async Task CheckInAsync_AlreadyCheckedIn_ThrowsArgumentException()
        {
            _booking.Status = BookingState.CheckedIn;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest(), _staffUserId));

            Assert.Equal(StaffCheckInRequestValidation.AlreadyCheckedInMessage, exception.Message);
        }

        [Fact]
        public async Task CheckInAsync_Cancelled_ThrowsArgumentException()
        {
            _booking.Status = BookingState.Cancelled;
            _booking.DeletedAt = DateTime.UtcNow;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest(), _staffUserId));

            Assert.Equal(StaffCheckInRequestValidation.CancelledMessage, exception.Message);
        }

        [Fact]
        public async Task CheckInAsync_OpenPointsNotConfirmed_ThrowsAndDoesNotSave()
        {
            _booking.Payments.RemoveAll(payment => payment.Kind == PaymentKind.Remainder);

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest(), _staffUserId));

            Assert.Equal(StaffCheckInRequestValidation.ConfirmOpenPointsMessage, exception.Message);
            _bookingRepository.Verify(x => x.CheckInAsync(It.IsAny<Booking>()), Times.Never);
        }

        [Fact]
        public async Task CheckInAsync_OpenPointsConfirmed_ChecksInAndLogsWhatWasOpen()
        {
            _booking.Payments.RemoveAll(payment => payment.Kind == PaymentKind.Remainder);

            await _sut.CheckInAsync(_booking.Id, new StaffCheckInRequest() { ConfirmOpenPoints = true, Note = "Betaalt morgen het restbedrag" }, _staffUserId);

            Assert.Equal(BookingState.CheckedIn, _booking.Status);
            BookingChange change = Assert.Single(_booking.Changes);
            Assert.Contains("€ 653,60 openstaand", change.Description);
            Assert.Equal("Betaalt morgen het restbedrag", change.Reason);
        }

        [Fact]
        public void OpenPoints_EverythingReady_IsEmpty()
        {
            Assert.Empty(CheckInPolicy.OpenPoints(_booking, unitClean: true));
        }

        [Fact]
        public void OpenPoints_MissingMoneyNamesBirthDatesAndCleaning_ListsEachOne()
        {
            _booking.NumberOfGuests = 4;
            _booking.Guests[1].BirthDate = null;
            _booking.Payments.Clear();

            List<string> points = CheckInPolicy.OpenPoints(_booking, unitClean: false);

            Assert.Equal(
            [
                "Nog € 817,00 openstaand.",
                "Borg nog niet ontvangen: € 250,00.",
                "2 reisgenoten zonder naam.",
                "1 persoon zonder geboortedatum.",
                "Het verblijf is nog niet schoon.",
            ], points);
        }

        [Fact]
        public async Task IsUnitCleanAsync_PreviousGuestsLeftAndNotCleaned_IsNotClean()
        {
            Booking previous = TestData.CreateBooking(Today, x => x.DepartureDate = Today);
            _bookingRepository.Setup(x => x.GetPreviousDepartureAsync(_booking.AccommodationUnitId, Today, _booking.Id)).ReturnsAsync(previous);
            _cleaningRepository.Setup(x => x.GetByBookingIdAsync(previous.Id)).ReturnsAsync(new Cleaning() { Status = CleaningStatus.InProgress });

            Assert.False(await CheckInPolicy.IsUnitCleanAsync(_booking, Today, _bookingRepository.Object, _cleaningRepository.Object));
        }

        [Fact]
        public async Task IsUnitCleanAsync_PreviousGuestsLeftAndCleaned_IsClean()
        {
            Booking previous = TestData.CreateBooking(Today, x => x.DepartureDate = Today);
            _bookingRepository.Setup(x => x.GetPreviousDepartureAsync(_booking.AccommodationUnitId, Today, _booking.Id)).ReturnsAsync(previous);
            _cleaningRepository.Setup(x => x.GetByBookingIdAsync(previous.Id)).ReturnsAsync(new Cleaning() { Status = CleaningStatus.Clean });

            Assert.True(await CheckInPolicy.IsUnitCleanAsync(_booking, Today, _bookingRepository.Object, _cleaningRepository.Object));
        }

        [Fact]
        public async Task IsUnitCleanAsync_PreviousGuestsHaveNotLeftYet_IsNotJudgedYet()
        {
            _booking.ArrivalDate = Today.AddDays(60);
            Booking previous = TestData.CreateBooking(Today, x => x.DepartureDate = Today.AddDays(5));
            _bookingRepository.Setup(x => x.GetPreviousDepartureAsync(_booking.AccommodationUnitId, _booking.ArrivalDate, _booking.Id)).ReturnsAsync(previous);

            Assert.True(await CheckInPolicy.IsUnitCleanAsync(_booking, Today, _bookingRepository.Object, _cleaningRepository.Object));
            _cleaningRepository.Verify(x => x.GetByBookingIdAsync(It.IsAny<Guid>()), Times.Never);
        }

        [Fact]
        public async Task IsUnitCleanAsync_NobodyStayedBefore_IsClean()
        {
            Assert.True(await CheckInPolicy.IsUnitCleanAsync(_booking, Today, _bookingRepository.Object, _cleaningRepository.Object));
        }

        [Fact]
        public async Task UpdateTravellersAsync_ChildUnder12_LowersTouristTaxAndDeposit()
        {
            _booking.NumberOfGuests = 3;
            _booking.TouristTax = 42m;
            _booking.TotalPrice = 800m;
            _booking.Deposit = 160m;
            StaffTravellersRequest request = new StaffTravellersRequest()
            {
                CoTravellers =
                [
                    new TravellerRequest() { Name = "Els Jansen", BirthDate = new DateOnly(1982, 5, 5) },
                    new TravellerRequest() { Name = "Pim Jansen", BirthDate = new DateOnly(2020, 3, 1) },
                ],
            };

            await _sut.UpdateTravellersAsync(_booking.Id, request, _staffUserId);

            Assert.Equal(28m, _booking.TouristTax);
            Assert.Equal(786m, _booking.TotalPrice);
            Assert.Equal(157.20m, _booking.Deposit);
            Assert.Equal(1, _booking.NumberOfChildrenUnder12);
            Assert.Contains("Nieuwe prijs € 786,00 (was € 800,00)", Assert.Single(_booking.Changes).Description);
            _bookingRepository.Verify(x => x.TryUpdateAsync(_booking, It.Is<List<BookingGuest>>(guests => guests.Count == 2)), Times.Once);
        }

        [Fact]
        public async Task UpdateTravellersAsync_SameAges_KeepsPrice()
        {
            StaffTravellersRequest request = new StaffTravellersRequest()
            {
                CoTravellers = [new TravellerRequest() { Name = "Els de Vries", BirthDate = new DateOnly(1982, 5, 5) }],
            };

            await _sut.UpdateTravellersAsync(_booking.Id, request, _staffUserId);

            Assert.Equal(TotalPrice, _booking.TotalPrice);
            Assert.Equal(163.40m, _booking.Deposit);
            Assert.Equal("Reisgenoten bijgewerkt: 2 van 2 personen met naam.", Assert.Single(_booking.Changes).Description);
        }

        [Fact]
        public async Task UpdateTravellersAsync_MoreTravellersThanTheParty_ThrowsAndDoesNotSave()
        {
            StaffTravellersRequest request = new StaffTravellersRequest()
            {
                CoTravellers = [new TravellerRequest() { Name = "Een" }, new TravellerRequest() { Name = "Twee" }],
            };

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateTravellersAsync(_booking.Id, request, _staffUserId));

            _bookingRepository.Verify(x => x.TryUpdateAsync(It.IsAny<Booking>(), It.IsAny<List<BookingGuest>>()), Times.Never);
        }

        [Fact]
        public async Task UpdateTravellersAsync_CheckedOut_ThrowsArgumentException()
        {
            _booking.Status = BookingState.CheckedOut;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateTravellersAsync(_booking.Id, new StaffTravellersRequest(), _staffUserId));

            Assert.Equal(StaffTravellersRequestValidation.ClosedMessage, exception.Message);
        }

        [Fact]
        public async Task CheckInAsync_UnknownBooking_ThrowsKeyNotFoundException()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.CheckInAsync(Guid.NewGuid(), new StaffCheckInRequest(), _staffUserId));
        }
    }
}
