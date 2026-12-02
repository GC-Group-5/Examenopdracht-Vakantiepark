using Moq;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Services;
using Vakantiepark.Application.Validations.Payments;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Reservations;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-47: staff record payments; paid and outstanding follow from the payments and the fixed price.
    public class PaymentServiceTests
    {
        private static readonly DateOnly Today = new DateOnly(2027, 5, 10);
        private const decimal TotalPrice = 817m;
        private const decimal Deposit = 163.40m;
        private const decimal SecurityDeposit = 250m;

        private readonly Mock<IBookingRepository> _bookingRepository = new Mock<IBookingRepository>();
        private readonly PaymentService _sut;
        private readonly Guid _staffUserId = Guid.NewGuid();
        private readonly Booking _booking;

        public PaymentServiceTests()
        {
            _booking = TestData.CreateBooking(Today, booking =>
            {
                booking.TotalPrice = TotalPrice;
                booking.Deposit = Deposit;
                booking.SecurityDeposit = SecurityDeposit;
                booking.Status = BookingState.AwaitingDeposit;
                booking.NumberOfGuests = 1;
                booking.Guests = [new BookingGuest() { Name = "Jan Jansen", BirthDate = new DateOnly(1980, 1, 1), IsMainBooker = true }];
            });
            _bookingRepository.Setup(x => x.GetByIdWithDetailsAsync(_booking.Id)).ReturnsAsync(_booking);
            _bookingRepository
                .Setup(x => x.AddPaymentAsync(_booking, It.IsAny<Payment>()))
                .Callback<Booking, Payment>((booking, payment) => booking.Payments.Add(payment))
                .Returns(Task.CompletedTask);

            _sut = new PaymentService(_bookingRepository.Object, new FixedTimeProvider(new DateTimeOffset(2027, 5, 10, 12, 0, 0, TimeSpan.Zero)));
        }

        [Fact]
        public async Task RecordAsync_FullDeposit_ConfirmsBookingAndLogsIt()
        {
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, Deposit), _staffUserId);

            Assert.Equal(BookingState.Confirmed, _booking.Status);
            Assert.Contains("boeking bevestigd", Assert.Single(_booking.Changes).Description);
            _bookingRepository.Verify(x => x.AddPaymentAsync(_booking, It.Is<Payment>(payment =>
                payment.Amount == Deposit
                && payment.Kind == PaymentKind.Deposit
                && payment.UserId == _staffUserId)), Times.Once);
        }

        [Fact]
        public async Task RecordAsync_PartOfDeposit_StaysAwaitingDeposit()
        {
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, 100m), _staffUserId);

            Assert.Equal(BookingState.AwaitingDeposit, _booking.Status);
        }

        [Fact]
        public async Task RecordAsync_DepositInTwoParts_ConfirmsOnSecondPayment()
        {
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, 100m), _staffUserId);
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, 63.40m), _staffUserId);

            Assert.Equal(BookingState.Confirmed, _booking.Status);
        }

        [Fact]
        public async Task RecordAsync_SecurityDeposit_DoesNotCountTowardsDeposit()
        {
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Borg, SecurityDeposit), _staffUserId);

            Assert.Equal(BookingState.AwaitingDeposit, _booking.Status);
            Assert.Equal(0m, PaymentTotals.Paid(_booking));
            Assert.Equal(SecurityDeposit, PaymentTotals.SecurityDepositPaid(_booking));
        }

        [Fact]
        public async Task RecordAsync_AfterDeposit_OutstandingIsPriceMinusPaid()
        {
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, Deposit), _staffUserId);

            Assert.Equal(Deposit, PaymentTotals.Paid(_booking));
            Assert.Equal(TotalPrice - Deposit, PaymentTotals.Outstanding(_booking));
            Assert.Equal(0m, PaymentTotals.ToRefund(_booking));
        }

        [Fact]
        public async Task RecordAsync_RemainderPaid_NothingOutstanding()
        {
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, Deposit), _staffUserId);
            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Restbedrag, TotalPrice - Deposit), _staffUserId);

            Assert.Equal(0m, PaymentTotals.Outstanding(_booking));
        }

        [Fact]
        public void Outstanding_ChangeToHigherPrice_IsNewPriceMinusPaid()
        {
            _booking.Payments.Add(TestPayment(PaymentKind.Deposit, Deposit));
            _booking.Payments.Add(TestPayment(PaymentKind.Remainder, TotalPrice - Deposit));

            _booking.TotalPrice = 950m;

            Assert.Equal(133m, PaymentTotals.Outstanding(_booking));
            Assert.Equal(0m, PaymentTotals.ToRefund(_booking));
        }

        [Fact]
        public void ToRefund_ChangeToLowerPrice_IsPaidMinusNewPrice()
        {
            _booking.Payments.Add(TestPayment(PaymentKind.Deposit, Deposit));
            _booking.Payments.Add(TestPayment(PaymentKind.Remainder, TotalPrice - Deposit));

            _booking.TotalPrice = 700m;

            Assert.Equal(0m, PaymentTotals.Outstanding(_booking));
            Assert.Equal(117m, PaymentTotals.ToRefund(_booking));
        }

        [Fact]
        public void Outstanding_CancelledBooking_OnlyCancellationFee()
        {
            _booking.Payments.Add(TestPayment(PaymentKind.Deposit, Deposit));
            _booking.DeletedAt = DateTime.UtcNow;
            _booking.CancellationFee = 408.50m;

            Assert.Equal(408.50m - Deposit, PaymentTotals.Outstanding(_booking));
        }

        [Fact]
        public async Task RecordAsync_RemainderWhileTravellerDetailsMissing_ThrowsAndDoesNotSave()
        {
            _booking.Status = BookingState.Confirmed;
            _booking.NumberOfGuests = 3;
            _booking.Guests.Add(new BookingGuest() { Name = "Els Jansen" });

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Restbedrag, 100m), _staffUserId));

            Assert.Equal(RecordPaymentRequestValidation.TravellersIncompleteMessage, exception.Message);
            _bookingRepository.Verify(x => x.AddPaymentAsync(It.IsAny<Booking>(), It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task RecordAsync_DepositWhileTravellerDetailsMissing_IsAllowed()
        {
            _booking.NumberOfGuests = 3;

            await _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, Deposit), _staffUserId);

            Assert.Equal(BookingState.Confirmed, _booking.Status);
        }

        [Fact]
        public async Task RecordAsync_MoreThanOutstanding_ThrowsAndDoesNotSave()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, TotalPrice + 1m), _staffUserId));

            _bookingRepository.Verify(x => x.AddPaymentAsync(It.IsAny<Booking>(), It.IsAny<Payment>()), Times.Never);
        }

        [Fact]
        public async Task RecordAsync_MoreThanSecurityDeposit_ThrowsArgumentException()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Borg, SecurityDeposit + 1m), _staffUserId));
        }

        [Fact]
        public async Task RecordAsync_DateInFuture_ThrowsArgumentException()
        {
            RecordPaymentRequest request = Request(PaymentKinds.Aanbetaling, Deposit);
            request.PaidOn = Today.AddDays(1);

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, request, _staffUserId));

            Assert.Equal(RecordPaymentRequestValidation.FutureDateMessage, exception.Message);
        }

        [Fact]
        public async Task RecordAsync_CancelledBooking_ThrowsArgumentException()
        {
            _booking.DeletedAt = DateTime.UtcNow;
            _booking.Status = BookingState.Cancelled;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, Deposit), _staffUserId));

            Assert.Equal(RecordPaymentRequestValidation.CancelledMessage, exception.Message);
        }

        [Fact]
        public async Task RecordAsync_DepositWhenAlreadyConfirmed_ThrowsArgumentException()
        {
            _booking.Status = BookingState.Confirmed;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, Request(PaymentKinds.Aanbetaling, 10m), _staffUserId));

            Assert.Equal(RecordPaymentRequestValidation.DepositAlreadyPaidMessage, exception.Message);
        }

        [Fact]
        public async Task RecordAsync_UnknownKind_ThrowsArgumentException()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.RecordAsync(_booking.Id, Request("Fooi", 10m), _staffUserId));
        }

        [Fact]
        public async Task RecordAsync_UnknownBooking_ThrowsKeyNotFoundException()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.RecordAsync(Guid.NewGuid(), Request(PaymentKinds.Aanbetaling, Deposit), _staffUserId));
        }

        private static RecordPaymentRequest Request(string kind, decimal amount) => new()
        {
            Kind = kind,
            Amount = amount,
            PaidOn = Today,
        };

        private static Payment TestPayment(PaymentKind kind, decimal amount) => new()
        {
            Kind = kind,
            Amount = amount,
            PaidOn = Today,
        };
    }
}
