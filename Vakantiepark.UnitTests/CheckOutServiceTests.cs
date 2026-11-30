using Moq;
using Vakantiepark.Application.Services;
using Vakantiepark.Application.Validations.Reservations;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Reservations;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-49: reception checks a guest out and settles the security deposit.
    public class CheckOutServiceTests
    {
        private static readonly DateOnly Today = new DateOnly(2027, 7, 14);
        private const decimal FullDeposit = 250m;

        private readonly Mock<IBookingRepository> _bookingRepository = new Mock<IBookingRepository>();
        private readonly CheckOutService _sut;
        private readonly Guid _staffUserId = Guid.NewGuid();
        private readonly Booking _booking;

        public CheckOutServiceTests()
        {
            _booking = TestData.CreateBooking(Today, booking =>
            {
                booking.Status = BookingState.CheckedIn;
                booking.SecurityDeposit = FullDeposit;
            });
            _bookingRepository.Setup(x => x.GetByIdWithDetailsAsync(_booking.Id)).ReturnsAsync(_booking);

            _sut = new CheckOutService(_bookingRepository.Object);
        }

        [Fact]
        public async Task CheckOutAsync_FullDeposit_IsCheckedOutWithoutNote()
        {
            await _sut.CheckOutAsync(_booking.Id, Request(FullDeposit), _staffUserId);

            Assert.Equal(BookingState.CheckedOut, _booking.Status);
            Assert.True(_booking.KeysReturned);
            Assert.Equal(FullDeposit, _booking.SecurityDepositReturned);
            _bookingRepository.Verify(x => x.CheckOutAsync(_booking), Times.Once);
        }

        [Fact]
        public async Task CheckOutAsync_LowerDepositWithNote_StoresAmountAndNoteWithStaffMember()
        {
            await _sut.CheckOutAsync(_booking.Id, Request(180m, "  Raam in de slaapkamer kapot  "), _staffUserId);

            Assert.Equal(180m, _booking.SecurityDepositReturned);
            BookingChange change = Assert.Single(_booking.Changes);
            Assert.Equal("Raam in de slaapkamer kapot", change.Reason);
            Assert.Equal(_staffUserId, change.UserId);
            Assert.StartsWith("Uitgecheckt", change.Description);
        }

        [Fact]
        public async Task CheckOutAsync_LowerDepositWithoutNote_Throws()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckOutAsync(_booking.Id, Request(180m, " "), _staffUserId));

            Assert.Equal(StaffCheckOutRequestValidation.NoteRequiredMessage, exception.Message);
            AssertNotCheckedOut();
        }

        [Theory]
        [InlineData(-0.01)]
        [InlineData(250.01)]
        public async Task CheckOutAsync_DepositOutsideBounds_Throws(double amount)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckOutAsync(_booking.Id, Request((decimal)amount, "Schade"), _staffUserId));

            AssertNotCheckedOut();
        }

        [Fact]
        public async Task CheckOutAsync_ZeroDepositWithNote_IsAllowed()
        {
            await _sut.CheckOutAsync(_booking.Id, Request(0m, "Veel schade"), _staffUserId);

            Assert.Equal(0m, _booking.SecurityDepositReturned);
        }

        [Theory]
        [InlineData(BookingState.Confirmed)]
        [InlineData(BookingState.AwaitingDeposit)]
        [InlineData(BookingState.CheckedOut)]
        [InlineData(BookingState.Cancelled)]
        public async Task CheckOutAsync_NotCheckedIn_Throws(BookingState state)
        {
            _booking.Status = state;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckOutAsync(_booking.Id, Request(FullDeposit), _staffUserId));

            Assert.Equal(StaffCheckOutRequestValidation.NotCheckedInMessage, exception.Message);
            _bookingRepository.Verify(x => x.CheckOutAsync(It.IsAny<Booking>()), Times.Never);
        }

        [Fact]
        public async Task CheckOutAsync_KeysNotReturned_Throws()
        {
            StaffCheckOutRequest request = Request(FullDeposit);
            request.KeysReturned = false;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CheckOutAsync(_booking.Id, request, _staffUserId));

            Assert.Equal(StaffCheckOutRequestValidation.KeysNotReturnedMessage, exception.Message);
            AssertNotCheckedOut();
        }

        [Fact]
        public async Task CheckOutAsync_UnknownBooking_ThrowsNotFound()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.CheckOutAsync(Guid.NewGuid(), Request(FullDeposit), _staffUserId));
        }

        private static StaffCheckOutRequest Request(decimal depositReturned, string? note = null)
            => new StaffCheckOutRequest()
            {
                KeysReturned = true,
                SecurityDepositReturned = depositReturned,
                Note = note,
            };

        private void AssertNotCheckedOut()
        {
            Assert.Equal(BookingState.CheckedIn, _booking.Status);
            Assert.Null(_booking.SecurityDepositReturned);
            _bookingRepository.Verify(x => x.CheckOutAsync(It.IsAny<Booking>()), Times.Never);
        }
    }
}
