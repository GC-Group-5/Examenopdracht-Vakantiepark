namespace Vakantiepark.Shared.DTOs.Booking
{
    public class MyBookingResponse : BookingResponse
    {
        public string AccommodationTypeName { get; set; } = string.Empty;
        public string Zone { get; set; } = string.Empty;
        public List<GuestResponse> Guests { get; set; } = [];
        public string Status { get; set; } = string.Empty;

        // US-12: what the page may offer, and the costs once the booking is cancelled.
        public bool CanCancel { get; set; }
        public bool CanChange { get; set; }

        // US-57: the last day the guest may change the booking himself (the last day of free cancellation).
        public DateOnly LastChangeDate { get; set; }
        public decimal? CancellationFee { get; set; }

        // US-46: where an unpaid deposit goes; empty on the staff detail page, which does not need it.
        public string BankAccountNumber { get; set; } = string.Empty;
        public string BankAccountName { get; set; } = string.Empty;

        // US-59: shown with the reception details, so the guest can call when the reception is closed.
        public string FaultPhoneNumber { get; set; } = string.Empty;

        // US-47: worked out from the payments and the fixed price, so a change recalculates them.
        // AmountPaid counts the deposit and the remainder; the security deposit is separate.
        public decimal AmountPaid { get; set; }
        public decimal AmountOutstanding { get; set; }
        public decimal AmountToRefund { get; set; }
        public decimal SecurityDepositPaid { get; set; }
    }
}
