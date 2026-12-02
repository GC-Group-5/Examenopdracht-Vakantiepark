namespace Vakantiepark.Shared.DTOs.Auth
{
    // Either a token (logged in), RequiresCode (a login code was emailed, see US-44)
    // or MustChangePassword (logged in with the temporary password from the account email, see US-29).
    public class LoginResponse
    {
        public bool RequiresCode { get; set; }
        public bool MustChangePassword { get; set; }
        public TokenResponse? Token { get; set; }

        // Only after a login code with "Onthoud dit apparaat": the browser keeps it and sends it with the next login.
        public string? DeviceToken { get; set; }
    }
}
