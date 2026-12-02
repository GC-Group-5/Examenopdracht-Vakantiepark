using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Users;

namespace Vakantiepark.Application.Extensions
{
    public static class UserExtensions
    {
        public static UserResponse ToResponse(this User user) => new()
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role.ToString(),
            IsActive = user.IsActive,
            TemporaryPasswordExpiresAt = user.TemporaryPasswordExpiresAt,
        };

        // Called after validation, so Role is one of the UserRole names.
        public static User ToEntity(this CreateUserRequest request, string email, string temporaryPasswordHash, DateTime temporaryPasswordExpiresAt) => new()
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = temporaryPasswordHash,
            TemporaryPasswordExpiresAt = temporaryPasswordExpiresAt,
            Role = Enum.Parse<UserRole>(request.Role),
            IsActive = true,
        };
    }
}
