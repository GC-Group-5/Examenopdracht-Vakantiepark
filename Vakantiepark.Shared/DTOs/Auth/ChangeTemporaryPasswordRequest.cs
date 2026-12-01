using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Auth
{
    // US-29: a new staff member replaces the temporary password from the account email with their own.
    public class ChangeTemporaryPasswordRequest
    {
        public const int MinimumPasswordLength = 10;

        [Required(ErrorMessage = "Vul je e-mailadres in.")]
        [EmailAddress(ErrorMessage = "Vul een geldig e-mailadres in.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vul het tijdelijke wachtwoord in.")]
        public string TemporaryPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Kies een nieuw wachtwoord.")]
        [StringLength(100, MinimumLength = MinimumPasswordLength, ErrorMessage = "Kies een wachtwoord van minimaal {2} tekens.")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Herhaal het nieuwe wachtwoord.")]
        [Compare(nameof(NewPassword), ErrorMessage = "De wachtwoorden zijn niet gelijk.")]
        public string RepeatNewPassword { get; set; } = string.Empty;
    }
}
