using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Reservations;

namespace Vakantiepark.Application.Extensions
{
    public static class PaymentExtensions
    {
        public static string ToText(this PaymentKind kind) => kind switch
        {
            PaymentKind.Deposit => PaymentKinds.Aanbetaling,
            PaymentKind.Remainder => PaymentKinds.Restbedrag,
            _ => PaymentKinds.Borg,
        };

        // Needs User loaded, so the page shows who recorded the payment.
        public static PaymentResponse ToResponse(this Payment payment) => new()
        {
            Amount = payment.Amount,
            Kind = payment.Kind.ToText(),
            PaidOn = payment.PaidOn,
            Note = payment.Note,
            RecordedBy = payment.User.FullName,
            RecordedAt = payment.CreatedAt,
        };
    }
}
