using Vakantiepark.Application.Extensions;
using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Application.Validations.Swimming
{
    // US-24: a guest cancels or moves his own swim reservation only while the slot has not
    // started and the park's cancellation term has not passed yet.
    public static class SwimReservationValidation
    {
        // Park wall time, same comparison style as IsAvailableTo: parkNow.DateTime runs on the park clock.
        public static bool IsCancellable(this SwimSlot slot, ParkSettings settings, DateTimeOffset parkNow)
        {
            if (slot.HasStarted(parkNow))
                return false;

            DateTime startAt = slot.Date.ToDateTime(slot.StartTime);
            return parkNow.DateTime <= startAt.AddMinutes(-settings.SwimCancellationMinutesBeforeStart);
        }

        public static void ValidateCancel(this SwimSlot slot, ParkSettings settings, DateTimeOffset parkNow)
        {
            if (!slot.IsCancellable(settings, parkNow))
                throw new ArgumentException($"Je kunt een zwemmoment tot {settings.SwimCancellationMinutesBeforeStart} minuten voor aanvang annuleren. Dat kan nu niet meer. Neem contact op met de receptie als je toch wilt annuleren.");
        }

        // US-24: moving is the same term as cancelling, with its own wording.
        public static void ValidateMove(this SwimSlot slot, ParkSettings settings, DateTimeOffset parkNow)
        {
            if (!slot.IsCancellable(settings, parkNow))
                throw new ArgumentException($"Je kunt een zwemmoment tot {settings.SwimCancellationMinutesBeforeStart} minuten voor aanvang verplaatsen. Dat kan nu niet meer.");
        }
    }
}
