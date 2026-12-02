using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Users;

namespace Vakantiepark.Application.Interfaces
{
    // US-29: the beheerder manages the accounts of medewerkers, beheerders and schoonmakers.
    public interface IUserService
    {
        Task<PagedResponse<UserResponse>> GetPageAsync(PagedRequest request);
        Task<UserResponse> CreateAsync(CreateUserRequest request);

        // currentUserId comes from the token, so nobody can block their own account.
        Task BlockAsync(Guid userId, Guid currentUserId);
        Task UnblockAsync(Guid userId);

        // Sends a new temporary password, valid for 24 hours again.
        Task ResetPasswordAsync(Guid userId, Guid currentUserId);
    }
}
