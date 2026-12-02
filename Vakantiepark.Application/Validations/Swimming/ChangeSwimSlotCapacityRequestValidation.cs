using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.Application.Validations.Swimming
{
    // US-25: the same limits as on the request, also when the API is called directly; a slot that has
    // started keeps the capacity it had, because its guests are already in the water.
    public static class ChangeSwimSlotCapacityRequestValidation
    {
        public const string StartedMessage = "Dit zwemmoment is al begonnen. De capaciteit kan niet meer worden gewijzigd.";
        public const string ReasonMessage = "Vul de reden van de wijziging in.";

        public static void Validate(this ChangeSwimSlotCapacityRequest request, bool slotHasStarted)
        {
            if (request.Capacity < 0 || request.Capacity > ChangeSwimSlotCapacityRequest.MaximumCapacity)
                throw new ArgumentException($"Vul een capaciteit van 0 tot en met {ChangeSwimSlotCapacityRequest.MaximumCapacity} personen in.");

            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException(ReasonMessage);

            if (request.Reason.Trim().Length > ChangeSwimSlotCapacityRequest.MaximumReasonLength)
                throw new ArgumentException($"De reden mag maximaal {ChangeSwimSlotCapacityRequest.MaximumReasonLength} tekens zijn.");

            if (slotHasStarted)
                throw new ArgumentException(StartedMessage);
        }
    }
}
