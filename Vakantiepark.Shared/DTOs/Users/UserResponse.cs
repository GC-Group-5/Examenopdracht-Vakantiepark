namespace Vakantiepark.Shared.DTOs.Users
{
    // US-29: one staff account in the beheerder's list. Role is one of Roles.Medewerker, Beheerder or Schoonmaker.
    public class UserResponse
    {
        public Guid Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}
