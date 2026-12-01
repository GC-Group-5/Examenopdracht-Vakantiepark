using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Repositories;

namespace Vakantiepark.IntegrationTests
{
    // US-47: a payment, the new status and the log line are saved together on a tracked booking.
    public class PaymentRepositoryTests : IClassFixture<PostgresFixture>
    {
        private static readonly DateOnly Today = new DateOnly(2027, 9, 6);

        private readonly PostgresFixture Database;

        public PaymentRepositoryTests(PostgresFixture database)
        {
            Database = database;
        }

        [Fact]
        public async Task AddPaymentAsync_SavesPaymentStatusAndChangeWithTheStaffMember()
        {
            Accommodation unit = await CreateUnitAsync();
            User staff = await CreateStaffAsync();
            Booking booking = TestData.CreateBooking(unit.Id, Today, Today.AddDays(7), x => x.Status = BookingState.AwaitingDeposit);
            await using (ApplicationDBContext setupContext = Database.CreateContext())
            {
                setupContext.Bookings.Add(booking);
                await setupContext.SaveChangesAsync();
            }

            await using (ApplicationDBContext context = Database.CreateContext())
            {
                BookingRepository repository = new BookingRepository(context);
                Booking tracked = (await repository.GetByIdWithDetailsAsync(booking.Id))!;
                tracked.Status = BookingState.Confirmed;
                tracked.Changes.Add(new BookingChange() { ChangedAt = DateTime.UtcNow, Description = "Betaling vastgelegd.", UserId = staff.Id });
                await repository.AddPaymentAsync(tracked, new Payment() { Amount = 163.40m, Kind = PaymentKind.Deposit, PaidOn = Today, UserId = staff.Id });
            }

            await using ApplicationDBContext readContext = Database.CreateContext();
            Booking saved = (await new BookingRepository(readContext).GetByIdWithDetailsAsync(booking.Id))!;
            Payment payment = Assert.Single(saved.Payments);
            Assert.Equal(163.40m, payment.Amount);
            Assert.Equal(PaymentKind.Deposit, payment.Kind);
            Assert.Equal(staff.FullName, payment.User.FullName);
            Assert.Equal(BookingState.Confirmed, saved.Status);
            Assert.Single(saved.Changes);
        }

        private async Task<Accommodation> CreateUnitAsync()
        {
            await using ApplicationDBContext context = Database.CreateContext();
            Accommodation unit = TestData.CreateUnit();
            context.Accommodations.Add(unit);
            await context.SaveChangesAsync();
            return unit;
        }

        private async Task<User> CreateStaffAsync()
        {
            await using ApplicationDBContext context = Database.CreateContext();
            User staff = new User()
            {
                Id = Guid.NewGuid(),
                FullName = "Mila Medewerker",
                Email = $"medewerker.{Guid.NewGuid():N}@example.nl",
                PasswordHash = "hash",
                Role = UserRole.Medewerker,
                CreatedAt = DateTime.UtcNow,
            };
            context.Users.Add(staff);
            await context.SaveChangesAsync();
            return staff;
        }
    }
}
