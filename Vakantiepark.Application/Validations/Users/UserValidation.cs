using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Auth;
using Vakantiepark.Shared.DTOs.Users;

namespace Vakantiepark.Application.Validations.Users
{
    // US-29: the rules for creating and blocking staff accounts and for replacing a temporary password.
    public static class UserValidation
    {
        public const string UnknownRoleMessage = "Kies Medewerker, Beheerder of Schoonmaker als rol.";
        public const string EmailInUseMessage = "Er is al een account met dit e-mailadres.";
        public const string OwnAccountMessage = "Je kunt je eigen account niet blokkeren.";
        public const string NoTemporaryPasswordMessage = "Je hebt al een eigen wachtwoord. Log in met dat wachtwoord.";
        public const string SameAsTemporaryMessage = "Kies een ander wachtwoord dan het tijdelijke.";
        public const string OwnPasswordResetMessage = "Je kunt je eigen wachtwoord hier niet opnieuw instellen.";
        public const string BlockedResetMessage = "Dit account is geblokkeerd. Deblokkeer het eerst, dan kun je een nieuw tijdelijk wachtwoord sturen.";

        // Only the names of UserRole count, so "Gast" or a number is refused.
        public static void Validate(this CreateUserRequest request, User? userWithSameEmail)
        {
            if (!Enum.GetNames<UserRole>().Contains(request.Role))
                throw new ArgumentException(UnknownRoleMessage);

            if (userWithSameEmail is not null)
                throw new ArgumentException(EmailInUseMessage);
        }

        // A beheerder who blocks their own account can no longer get back in to undo it.
        public static void ValidateBlock(this User user, Guid currentUserId)
        {
            if (user.Id == currentUserId)
                throw new ArgumentException(OwnAccountMessage);
        }

        // Resetting your own password would end your own login; a blocked account cannot log in with it anyway.
        public static void ValidateResetPassword(this User user, Guid currentUserId)
        {
            if (user.Id == currentUserId)
                throw new ArgumentException(OwnPasswordResetMessage);

            if (!user.IsActive)
                throw new ArgumentException(BlockedResetMessage);
        }

        // The user is already checked like a login (password, blocked, expired) in AuthService.
        public static void Validate(this ChangeTemporaryPasswordRequest request, User user)
        {
            if (user.TemporaryPasswordExpiresAt is null)
                throw new ArgumentException(NoTemporaryPasswordMessage);

            if (request.NewPassword == request.TemporaryPassword)
                throw new ArgumentException(SameAsTemporaryMessage);
        }
    }
}
