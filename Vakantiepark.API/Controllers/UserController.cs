using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.API.Extensions;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Users;

namespace Vakantiepark.API.Controllers
{
    // US-29: only the beheerder creates and blocks staff accounts.
    [ApiController]
    [Authorize(Roles = Roles.Beheerder)]
    [Route("[controller]")]
    public class UserController : ApiControllerBase
    {
        private readonly IUserService UserService;

        public UserController(IUserService userService)
        {
            UserService = userService;
        }

        [HttpGet]
        public async Task<IActionResult> GetPageAsync([FromQuery] PagedRequest request)
            => await RunAsync(() => UserService.GetPageAsync(request));

        [HttpPost]
        public async Task<IActionResult> CreateAsync(CreateUserRequest request)
            => await RunAsync(() => UserService.CreateAsync(request), "Het account is aangemaakt. De nieuwe gebruiker krijgt een e-mail met een tijdelijk wachtwoord.");

        [HttpPost("{id:guid}/Block")]
        public async Task<IActionResult> BlockAsync(Guid id)
            => await RunAsync(() => UserService.BlockAsync(id, CurrentUserId()), "Het account is geblokkeerd.");

        [HttpPost("{id:guid}/Unblock")]
        public async Task<IActionResult> UnblockAsync(Guid id)
            => await RunAsync(() => UserService.UnblockAsync(id), "Het account is weer actief.");

        [HttpPost("{id:guid}/ResetPassword")]
        public async Task<IActionResult> ResetPasswordAsync(Guid id)
            => await RunAsync(() => UserService.ResetPasswordAsync(id, CurrentUserId()), "De gebruiker krijgt een e-mail met een nieuw tijdelijk wachtwoord.");

        // The beheerder comes from the token, so blocking "yourself" is checked against who is really logged in.
        private Guid CurrentUserId()
            => User.GetUserId() ?? throw new UnauthorizedAccessException("Log opnieuw in.");
    }
}
