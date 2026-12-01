using System.Globalization;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Payments;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Services
{
    // US-47: the booking is confirmed as soon as the payments cover the deposit (US-46). Every payment
    // also lands in the change log, so the detail page shows who recorded it and when.
    public class PaymentService : IPaymentService
    {
        public const string NotFoundMessage = "Deze reservering bestaat niet.";

        private static readonly CultureInfo Dutch = new CultureInfo("nl-NL");

        private readonly IBookingRepository BookingRepository;
        private readonly TimeProvider TimeProvider;

        public PaymentService(IBookingRepository bookingRepository, TimeProvider timeProvider)
        {
            BookingRepository = bookingRepository;
            TimeProvider = timeProvider;
        }

        public async Task RecordAsync(Guid bookingId, RecordPaymentRequest request, Guid staffUserId)
        {
            Booking booking = await BookingRepository.GetByIdWithDetailsAsync(bookingId)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            request.Validate(booking, TimeProvider.GetToday());

            Payment payment = new Payment()
            {
                Amount = request.Amount!.Value,
                Kind = request.ToPaymentKind(),
                PaidOn = request.PaidOn!.Value,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
                UserId = staffUserId,
            };

            bool depositNowPaid = booking.Status == BookingState.AwaitingDeposit
                && payment.Kind != PaymentKind.SecurityDeposit
                && PaymentTotals.Paid(booking) + payment.Amount >= booking.Deposit;
            if (depositNowPaid)
                booking.Status = BookingState.Confirmed;

            // No Id: EF then sees a new row; a set Id on a tracked booking makes it try an UPDATE.
            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = $"Betaling vastgelegd: {payment.Kind.ToText().ToLowerInvariant()} {payment.Amount.ToString("C", Dutch)}, betaald op {payment.PaidOn:dd-MM-yyyy}."
                    + (depositNowPaid ? " Aanbetaling binnen, boeking bevestigd." : string.Empty),
                Reason = payment.Note,
                UserId = staffUserId,
            });

            await BookingRepository.AddPaymentAsync(booking, payment);
        }
    }
}
