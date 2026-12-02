using System.ComponentModel.DataAnnotations;

namespace Vakantiepark.Shared.DTOs.Users
{
    // US-29: the password is not part of the request; the new user gets a temporary one by email.
    public class CreateUserRequest
    {
        [Required(ErrorMessage = "Vul de naam in.")]
        [MaxLength(100, ErrorMessage = "De naam mag maximaal {1} tekens bevatten.")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vul het e-mailadres in.")]
        [EmailAddress(ErrorMessage = "Vul een geldig e-mailadres in.")]
        [MaxLength(254, ErrorMessage = "Het e-mailadres mag maximaal {1} tekens bevatten.")]
        public string Email { get; set; } = string.Empty;

        // One of Roles.Medewerker, Roles.Beheerder or Roles.Schoonmaker.
        [Required(ErrorMessage = "Kies een rol.")]
        public string Role { get; set; } = string.Empty;
    }
}
