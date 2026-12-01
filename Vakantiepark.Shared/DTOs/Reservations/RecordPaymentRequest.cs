using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Reservations
{
    // US-47: a payment a staff member has received. Kind is one of PaymentKinds; the server checks the
    // amount against what is still open.
    public class RecordPaymentRequest
    {
        [Required(ErrorMessage = "Vul het bedrag in.")]
        [Range(0.01, 1000000, ErrorMessage = "Vul een bedrag groter dan € 0,00 in.")]
        public decimal? Amount { get; set; }

        [Required(ErrorMessage = "Kies wat er betaald is.")]
        public string Kind { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vul de datum van de betaling in.")]
        public DateOnly? PaidOn { get; set; }

        [StringLength(500, ErrorMessage = "De opmerking mag maximaal 500 tekens zijn.")]
        public string? Note { get; set; }
    }
}
