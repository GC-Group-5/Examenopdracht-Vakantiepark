using Moq;
using Vakantiepark.Application.Services;
using Vakantiepark.Application.Settings;
using Vakantiepark.Application.Validations.Users;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Users;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-29: the beheerder creates staff accounts with a temporary password and can block them.
    public class UserServiceTests
    {
        private const string PasswordHash = "temporary-password-hash";

        private readonly Mock<IUserRepository> _userRepository = new Mock<IUserRepository>();
        private readonly Mock<IPasswordHasher> _passwordHasher = new Mock<IPasswordHasher>();
        private readonly Mock<IEmailSender> _emailSender = new Mock<IEmailSender>();
        private readonly FixedTimeProvider _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        private readonly User _beheerder = TestData.CreateUser(x => x.Role = UserRole.Beheerder);
        private readonly User _medewerker = TestData.CreateUser();
        private readonly UserService _sut;

        public UserServiceTests()
        {
            _userRepository.Setup(x => x.GetByIdAsync(_medewerker.Id)).ReturnsAsync(_medewerker);
            _userRepository.Setup(x => x.GetByIdAsync(_beheerder.Id)).ReturnsAsync(_beheerder);
            _userRepository.Setup(x => x.AddAsync(It.IsAny<User>())).ReturnsAsync((User user) => user);
            _passwordHasher.Setup(x => x.Hash(It.IsAny<string>())).Returns(PasswordHash);

            _sut = new UserService(_userRepository.Object, _passwordHasher.Object, _emailSender.Object, new FrontendSettings { BaseUrl = "https://localhost:4200" }, _timeProvider);
        }

        private static CreateUserRequest NewUser(string role = Roles.Schoonmaker)
            => new CreateUserRequest() { FullName = " Sam Schoonmaker ", Email = " Sam@DropUut.example ", Role = role };

        [Fact]
        public async Task CreateAsync_NewUser_SavesUserWithHashedTemporaryPasswordAndSendsEmail()
        {
            string? temporaryPassword = null;
            _passwordHasher.Setup(x => x.Hash(It.IsAny<string>())).Callback((string password) => temporaryPassword = password).Returns(PasswordHash);

            UserResponse response = await _sut.CreateAsync(NewUser());

            Assert.Equal("sam@dropuut.example", response.Email);
            Assert.Equal(Roles.Schoonmaker, response.Role);
            Assert.True(response.IsActive);
            Assert.Equal(UserService.TemporaryPasswordLength, temporaryPassword?.Length);
            _userRepository.Verify(x => x.AddAsync(It.Is<User>(user =>
                user.FullName == "Sam Schoonmaker"
                && user.Email == "sam@dropuut.example"
                && user.Role == UserRole.Schoonmaker
                && user.PasswordHash == PasswordHash
                && user.TemporaryPasswordExpiresAt == new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc))), Times.Once);
            _emailSender.Verify(x => x.SendAsync("sam@dropuut.example", It.IsAny<string>(), It.Is<string>(html => html.Contains(temporaryPassword!)), It.Is<string>(text => text.Contains(temporaryPassword!))), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_EmailAlreadyUsed_ThrowsArgumentExceptionAndSavesNothing()
        {
            _userRepository.Setup(x => x.GetByEmailAsync("sam@dropuut.example")).ReturnsAsync(TestData.CreateUser());

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateAsync(NewUser()));

            Assert.Equal(UserValidation.EmailInUseMessage, exception.Message);
            _userRepository.Verify(x => x.AddAsync(It.IsAny<User>()), Times.Never);
            _emailSender.Verify(x => x.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Theory]
        [InlineData(Roles.Gast)]
        [InlineData("1")]
        public async Task CreateAsync_UnknownRole_ThrowsArgumentExceptionAndSavesNothing(string role)
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateAsync(NewUser(role)));

            Assert.Equal(UserValidation.UnknownRoleMessage, exception.Message);
            _userRepository.Verify(x => x.AddAsync(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task BlockAsync_OtherUser_IsNoLongerActive()
        {
            await _sut.BlockAsync(_medewerker.Id, _beheerder.Id);

            Assert.False(_medewerker.IsActive);
            _userRepository.Verify(x => x.UpdateAsync(_medewerker), Times.Once);
        }

        [Fact]
        public async Task BlockAsync_OwnAccount_ThrowsArgumentExceptionAndSavesNothing()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.BlockAsync(_beheerder.Id, _beheerder.Id));

            Assert.Equal(UserValidation.OwnAccountMessage, exception.Message);
            Assert.True(_beheerder.IsActive);
            _userRepository.Verify(x => x.UpdateAsync(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task BlockAsync_UnknownUser_ThrowsKeyNotFoundException()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.BlockAsync(Guid.NewGuid(), _beheerder.Id));
        }

        [Fact]
        public async Task UnblockAsync_BlockedUser_IsActiveAgain()
        {
            _medewerker.IsActive = false;

            await _sut.UnblockAsync(_medewerker.Id);

            Assert.True(_medewerker.IsActive);
            _userRepository.Verify(x => x.UpdateAsync(_medewerker), Times.Once);
        }

        [Fact]
        public async Task UnblockAsync_UserWasLockedOut_ClearsTheLockout()
        {
            _medewerker.IsActive = false;
            _medewerker.FailedLoginAttempts = 5;
            _medewerker.LockoutEnd = new DateTime(2026, 12, 1, 9, 10, 0, DateTimeKind.Utc);

            await _sut.UnblockAsync(_medewerker.Id);

            Assert.Equal(0, _medewerker.FailedLoginAttempts);
            Assert.Null(_medewerker.LockoutEnd);
        }

        [Fact]
        public async Task ResetPasswordAsync_ExpiredTemporaryPassword_SetsNewTemporaryPasswordAndSendsEmail()
        {
            string? temporaryPassword = null;
            _passwordHasher.Setup(x => x.Hash(It.IsAny<string>())).Callback((string password) => temporaryPassword = password).Returns(PasswordHash);
            _medewerker.TemporaryPasswordExpiresAt = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);
            _medewerker.FailedLoginAttempts = 3;

            await _sut.ResetPasswordAsync(_medewerker.Id, _beheerder.Id);

            Assert.Equal(PasswordHash, _medewerker.PasswordHash);
            Assert.Equal(new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc), _medewerker.TemporaryPasswordExpiresAt);
            Assert.Equal(0, _medewerker.FailedLoginAttempts);
            Assert.Equal(UserService.TemporaryPasswordLength, temporaryPassword?.Length);
            _userRepository.Verify(x => x.UpdateAsync(_medewerker), Times.Once);
            _emailSender.Verify(x => x.SendAsync(_medewerker.Email, It.IsAny<string>(), It.Is<string>(html => html.Contains(temporaryPassword!)), It.Is<string>(text => text.Contains(temporaryPassword!))), Times.Once);
        }

        [Fact]
        public async Task ResetPasswordAsync_OwnAccount_ThrowsArgumentExceptionAndChangesNothing()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ResetPasswordAsync(_beheerder.Id, _beheerder.Id));

            Assert.Equal(UserValidation.OwnPasswordResetMessage, exception.Message);
            VerifyNothingSavedOrSent();
        }

        [Fact]
        public async Task ResetPasswordAsync_BlockedUser_ThrowsArgumentExceptionAndChangesNothing()
        {
            _medewerker.IsActive = false;

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => _sut.ResetPasswordAsync(_medewerker.Id, _beheerder.Id));

            Assert.Equal(UserValidation.BlockedResetMessage, exception.Message);
            VerifyNothingSavedOrSent();
        }

        [Fact]
        public async Task ResetPasswordAsync_UnknownUser_ThrowsKeyNotFoundException()
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.ResetPasswordAsync(Guid.NewGuid(), _beheerder.Id));

            VerifyNothingSavedOrSent();
        }

        private void VerifyNothingSavedOrSent()
        {
            _userRepository.Verify(x => x.UpdateAsync(It.IsAny<User>()), Times.Never);
            _emailSender.Verify(x => x.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }
    }
}
