using System.Globalization;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Validations.Payments
{
    // US-47: a payment can never make the guest pay more than the stay or the security deposit costs.
    public static class RecordPaymentRequestValidation
    {
        public const string CancelledMessage = "Bij een geannuleerde boeking kan geen betaling worden vastgelegd.";
        public const string AmountMessage = "Vul een bedrag groter dan € 0,00 in.";
        public const string DateMessage = "Vul de datum van de betaling in.";
        public const string FutureDateMessage = "De datum van de betaling kan niet in de toekomst liggen.";
        public const string DepositAlreadyPaidMessage = "De aanbetaling is al binnen. Leg de betaling vast als restbedrag.";
        public const string TravellersIncompleteMessage = "Vul eerst de namen en geboortedata van alle reisgenoten in. Daarna is de prijs definitief en kan het restbedrag worden betaald.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        public static PaymentKind ToPaymentKind(this RecordPaymentRequest request) => request.Kind.Trim() switch
        {
            PaymentKinds.Aanbetaling => PaymentKind.Deposit,
            PaymentKinds.Restbedrag => PaymentKind.Remainder,
            PaymentKinds.Borg => PaymentKind.SecurityDeposit,
            _ => throw new ArgumentException("Kies Aanbetaling, Restbedrag of Borg."),
        };

        // Fully qualified: inside Validations, "Booking" is the namespace Validations.Booking.
        public static void Validate(this RecordPaymentRequest request, Vakantiepark.Domain.Entities.Booking booking, DateOnly today)
        {
            if (booking.DeletedAt is not null)
                throw new ArgumentException(CancelledMessage);

            PaymentKind kind = request.ToPaymentKind();

            if (request.Amount is not decimal amount || amount <= 0m)
                throw new ArgumentException(AmountMessage);

            if (request.PaidOn is not DateOnly paidOn)
                throw new ArgumentException(DateMessage);

            if (paidOn > today)
                throw new ArgumentException(FutureDateMessage);

            if (kind == PaymentKind.Deposit && booking.Status != BookingState.AwaitingDeposit)
                throw new ArgumentException(DepositAlreadyPaidMessage);

            if (kind == PaymentKind.Remainder && !CheckInPolicy.HasAllTravellerDetails(booking))
                throw new ArgumentException(TravellersIncompleteMessage);

            if (kind == PaymentKind.SecurityDeposit)
            {
                decimal securityDepositOpen = booking.SecurityDeposit - PaymentTotals.SecurityDepositPaid(booking);
                if (amount > securityDepositOpen)
                    throw new ArgumentException($"Van de borg staat nog {securityDepositOpen.ToString("C", Dutch)} open; het bedrag mag niet hoger zijn.");

                return;
            }

            decimal outstanding = PaymentTotals.Outstanding(booking);
            if (amount > outstanding)
                throw new ArgumentException($"Er staat nog {outstanding.ToString("C", Dutch)} open; het bedrag mag niet hoger zijn.");
        }
    }
}
