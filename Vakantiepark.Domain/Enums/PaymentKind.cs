namespace Vakantiepark.Domain.Enums
{
    // US-47: what a payment is for. Deposit and Remainder pay the price of the stay; the security
    // deposit is separate and goes back to the guest at check-out (US-49). Stored as text.
    public enum PaymentKind
    {
        Deposit,
        Remainder,
        SecurityDeposit,
    }
}
