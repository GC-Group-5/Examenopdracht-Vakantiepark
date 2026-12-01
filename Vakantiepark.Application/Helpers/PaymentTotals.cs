using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;

namespace Vakantiepark.Application.Helpers
{
    // US-47: what is paid and still open always follows from the payments and the price on the booking.
    // Nothing is stored, so after a change (by the guest or staff) the outstanding amount is right at once.
    // Needs the booking's Payments loaded.
    public static class PaymentTotals
    {
        // The full price, or only the cancellation fee once the booking is cancelled.
        public static decimal AmountDue(Booking booking)
            => booking.DeletedAt is not null ? booking.CancellationFee ?? 0m : booking.TotalPrice;

        // Deposit and remainder; the security deposit is separate money that goes back at check-out.
        public static decimal Paid(Booking booking)
            => booking.Payments
                .Where(payment => payment.DeletedAt is null && payment.Kind != PaymentKind.SecurityDeposit)
                .Sum(payment => payment.Amount);

        public static decimal Outstanding(Booking booking)
            => Math.Max(0m, AmountDue(booking) - Paid(booking));

        // More paid than due, e.g. after a change to a cheaper stay.
        public static decimal ToRefund(Booking booking)
            => Math.Max(0m, Paid(booking) - AmountDue(booking));

        public static decimal SecurityDepositPaid(Booking booking)
            => booking.Payments
                .Where(payment => payment.DeletedAt is null && payment.Kind == PaymentKind.SecurityDeposit)
                .Sum(payment => payment.Amount);
    }
}
