using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Users;

namespace Vakantiepark.UI.Application.Interfaces
{
    // US-29: the beheerder manages the staff accounts.
    public interface IUserService
    {
        Task<ApiResponse<PagedResponse<UserResponse>>> GetPageAsync(PagedRequest request);
        Task<ApiResponse<UserResponse>> CreateAsync(CreateUserRequest request);
        Task<ApiResponse<object>> BlockAsync(Guid id);
        Task<ApiResponse<object>> UnblockAsync(Guid id);
        Task<ApiResponse<object>> ResetPasswordAsync(Guid id);
    }
}
