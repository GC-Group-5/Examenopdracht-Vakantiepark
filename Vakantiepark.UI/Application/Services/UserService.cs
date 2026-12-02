using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Users;
using Vakantiepark.UI.Application.Extensions;
using Vakantiepark.UI.Application.Interfaces;

namespace Vakantiepark.UI.Application.Services
{
    // Block, Unblock and ResetPassword take no body; the beheerder comes from the token.
    public class UserService : IUserService
    {
        private readonly IHttpService HttpService;

        public UserService(IHttpService httpService)
        {
            HttpService = httpService;
        }

        public async Task<ApiResponse<PagedResponse<UserResponse>>> GetPageAsync(PagedRequest request)
            => await HttpService.GetAsync<PagedResponse<UserResponse>>(request.ToPagingQuery().ToUrl("/User"));

        public async Task<ApiResponse<UserResponse>> CreateAsync(CreateUserRequest request)
            => await HttpService.PostAsync<UserResponse, CreateUserRequest>("/User", request);

        public async Task<ApiResponse<object>> BlockAsync(Guid id)
            => await HttpService.PostAsync<object, object>($"/User/{id}/Block", new object());

        public async Task<ApiResponse<object>> UnblockAsync(Guid id)
            => await HttpService.PostAsync<object, object>($"/User/{id}/Unblock", new object());

        public async Task<ApiResponse<object>> ResetPasswordAsync(Guid id)
            => await HttpService.PostAsync<object, object>($"/User/{id}/ResetPassword", new object());
    }
}
