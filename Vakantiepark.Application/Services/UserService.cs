using System.Security.Cryptography;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Settings;
using Vakantiepark.Application.Validations.Paging;
using Vakantiepark.Application.Validations.Users;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Domain.Paging;
using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Users;

namespace Vakantiepark.Application.Services
{
    // US-29: accounts are never deleted, only blocked; a blocked account can no longer log in (AuthService).
    public class UserService : IUserService
    {
        public const int TemporaryPasswordLength = 12;
        public const int TemporaryPasswordValidHours = 24;
        public const string NotFoundMessage = "Dit account bestaat niet.";

        // No 0/O and 1/l/I, so the password can be typed over from the email without mistakes.
        private const string TemporaryPasswordCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
        private const string AccountCreatedSubject = "Je account voor Vakantiepark D'r op Uut";
        private const string PasswordResetSubject = "Je nieuwe tijdelijke wachtwoord voor Vakantiepark D'r op Uut";
        private const string LoginPath = "/beheer/inloggen";

        private readonly IUserRepository UserRepository;
        private readonly IPasswordHasher PasswordHasher;
        private readonly IEmailSender EmailSender;
        private readonly FrontendSettings FrontendSettings;
        private readonly TimeProvider TimeProvider;

        public UserService(IUserRepository userRepository, IPasswordHasher passwordHasher, IEmailSender emailSender, FrontendSettings frontendSettings, TimeProvider timeProvider)
        {
            UserRepository = userRepository;
            PasswordHasher = passwordHasher;
            EmailSender = emailSender;
            FrontendSettings = frontendSettings;
            TimeProvider = timeProvider;
        }

        public async Task<PagedResponse<UserResponse>> GetPageAsync(PagedRequest request)
        {
            request.ValidatePaging();

            PagedResult<User> result = await UserRepository.GetPageAsync(request.Page, request.PageSize);
            return result.ToPagedResponse(request, user => user.ToResponse());
        }

        public async Task<UserResponse> CreateAsync(CreateUserRequest request)
        {
            // Emails are stored lowercased (see UserRepository).
            string email = request.Email.Trim().ToLowerInvariant();
            request.Validate(await UserRepository.GetByEmailAsync(email));

            string temporaryPassword = CreateTemporaryPassword();
            User user = await UserRepository.AddAsync(request.ToEntity(email, PasswordHasher.Hash(temporaryPassword), TemporaryPasswordExpiresAt()));

            await SendTemporaryPasswordAsync(user, temporaryPassword, EmailTemplate.AccountCreated, AccountCreatedSubject);
            return user.ToResponse();
        }

        // Also the way out when the first email never arrived or the 24 hours passed: the old password stops working.
        public async Task ResetPasswordAsync(Guid userId, Guid currentUserId)
        {
            User user = await GetUserAsync(userId);
            user.ValidateResetPassword(currentUserId);

            string temporaryPassword = CreateTemporaryPassword();
            user.PasswordHash = PasswordHasher.Hash(temporaryPassword);
            user.TemporaryPasswordExpiresAt = TemporaryPasswordExpiresAt();
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
            await UserRepository.UpdateAsync(user);

            await SendTemporaryPasswordAsync(user, temporaryPassword, EmailTemplate.PasswordReset, PasswordResetSubject);
        }

        public async Task BlockAsync(Guid userId, Guid currentUserId)
        {
            User user = await GetUserAsync(userId);
            user.ValidateBlock(currentUserId);

            user.IsActive = false;
            await UserRepository.UpdateAsync(user);
        }

        public async Task UnblockAsync(Guid userId)
        {
            User user = await GetUserAsync(userId);

            // A lockout from before the block would otherwise still keep the user out.
            user.IsActive = true;
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = null;
            await UserRepository.UpdateAsync(user);
        }

        private async Task<User> GetUserAsync(Guid userId)
            => await UserRepository.GetByIdAsync(userId)
                ?? throw new KeyNotFoundException(NotFoundMessage);

        private static string CreateTemporaryPassword()
            => RandomNumberGenerator.GetString(TemporaryPasswordCharacters, TemporaryPasswordLength);

        private DateTime TemporaryPasswordExpiresAt()
            => TimeProvider.GetUtcNow().UtcDateTime.AddHours(TemporaryPasswordValidHours);

        private async Task SendTemporaryPasswordAsync(User user, string temporaryPassword, string templateName, string subject)
        {
            RenderedEmail email = EmailTemplate.Render(templateName, new Dictionary<string, string>
            {
                ["Name"] = user.FullName,
                ["Email"] = user.Email,
                ["TemporaryPassword"] = temporaryPassword,
                ["ValidHours"] = TemporaryPasswordValidHours.ToString(),
                ["LoginUrl"] = FrontendSettings.BaseUrl.TrimEnd('/') + LoginPath
            });

            await EmailSender.SendAsync(user.Email, subject, email.HtmlBody, email.TextBody);
        }
    }
}
