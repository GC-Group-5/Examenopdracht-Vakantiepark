using Microsoft.EntityFrameworkCore;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Repositories;

namespace Vakantiepark.IntegrationTests
{
    // US-32: the cleanings of departures, against a real PostgreSQL. Every test uses its own unit.
    public class CleaningRepositoryTests : IClassFixture<PostgresFixture>
    {
        private static readonly DateOnly Today = new DateOnly(2027, 8, 2);

        private readonly PostgresFixture Database;

        public CleaningRepositoryTests(PostgresFixture database)
        {
            Database = database;
        }

        [Fact]
        public async Task GetByBookingIdsAsync_ReturnsOnlyTheseBookingsWithTheCleaner()
        {
            Accommodation unit = await CreateUnitAsync();
            User cleaner = await CreateCleanerAsync();
            Booking first = TestData.CreateBooking(unit.Id, Today.AddDays(-4), Today);
            Booking second = TestData.CreateBooking(unit.Id, Today.AddDays(3), Today.AddDays(6));
            await SaveAsync(first, second);
            await SaveAsync(CreateCleaning(first, unit, cleaner), CreateCleaning(second, unit, cleaner));

            await using ApplicationDBContext context = Database.CreateContext();
            List<Cleaning> cleanings = await new CleaningRepository(context).GetByBookingIdsAsync([first.Id]);

            Cleaning cleaning = Assert.Single(cleanings);
            Assert.Equal(first.Id, cleaning.BookingId);
            Assert.Equal(cleaner.FullName, cleaning.User?.FullName);
        }

        [Fact]
        public async Task SaveAsync_SecondCleaningForTheSameDeparture_IsRefused()
        {
            Accommodation unit = await CreateUnitAsync();
            User cleaner = await CreateCleanerAsync();
            Booking departure = TestData.CreateBooking(unit.Id, Today.AddDays(-4), Today);
            await SaveAsync(departure);
            await SaveAsync(CreateCleaning(departure, unit, cleaner));

            await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(CreateCleaning(departure, unit, cleaner)));
        }

        [Fact]
        public async Task GetByBookingIdAsync_SavesStatusChanges()
        {
            Accommodation unit = await CreateUnitAsync();
            User cleaner = await CreateCleanerAsync();
            Booking departure = TestData.CreateBooking(unit.Id, Today.AddDays(-4), Today);
            await SaveAsync(departure);
            await SaveAsync(CreateCleaning(departure, unit, cleaner));

            await using (ApplicationDBContext context = Database.CreateContext())
            {
                CleaningRepository repository = new CleaningRepository(context);
                Cleaning cleaning = (await repository.GetByBookingIdAsync(departure.Id))!;
                cleaning.Status = CleaningStatus.Clean;
                cleaning.FinishedAt = DateTime.UtcNow;
                await repository.UpdateAsync(cleaning);
            }

            await using ApplicationDBContext readContext = Database.CreateContext();
            Cleaning? saved = await new CleaningRepository(readContext).GetByBookingIdAsync(departure.Id);
            Assert.Equal(CleaningStatus.Clean, saved?.Status);
            Assert.NotNull(saved?.FinishedAt);
        }

        [Fact]
        public async Task GetFinishedBetweenAsync_OnlyFinishedInThePeriodNewestFirst()
        {
            Accommodation unit = await CreateUnitAsync();
            User cleaner = await CreateCleanerAsync();
            DateTime periodStart = new DateTime(2031, 3, 1, 0, 0, 0, DateTimeKind.Utc);
            Booking older = TestData.CreateBooking(unit.Id, new DateOnly(2031, 2, 20), new DateOnly(2031, 3, 2));
            Booking newer = TestData.CreateBooking(unit.Id, new DateOnly(2031, 3, 2), new DateOnly(2031, 3, 5));
            Booking busy = TestData.CreateBooking(unit.Id, new DateOnly(2031, 3, 5), new DateOnly(2031, 3, 8));
            Booking before = TestData.CreateBooking(unit.Id, new DateOnly(2031, 2, 10), new DateOnly(2031, 2, 15));
            await SaveAsync(older, newer, busy, before);
            await SaveAsync(
                Finished(CreateCleaning(older, unit, cleaner), periodStart.AddDays(1)),
                Finished(CreateCleaning(newer, unit, cleaner), periodStart.AddDays(4)),
                CreateCleaning(busy, unit, cleaner),
                Finished(CreateCleaning(before, unit, cleaner), periodStart.AddDays(-14)));

            await using ApplicationDBContext context = Database.CreateContext();
            List<Cleaning> cleanings = await new CleaningRepository(context).GetFinishedBetweenAsync(periodStart, periodStart.AddDays(10));

            Assert.Equal(new List<Guid>() { newer.Id, older.Id }, cleanings.Select(cleaning => cleaning.BookingId).ToList());
            Assert.All(cleanings, cleaning => Assert.Equal(unit.Code, cleaning.AccommodationUnit.Code));
            Assert.All(cleanings, cleaning => Assert.Equal(cleaner.FullName, cleaning.User?.FullName));
        }

        private static Cleaning Finished(Cleaning cleaning, DateTime finishedAt)
        {
            cleaning.Status = CleaningStatus.Clean;
            cleaning.FinishedAt = finishedAt;
            return cleaning;
        }

        private static Cleaning CreateCleaning(Booking booking, Accommodation unit, User cleaner)
            => new Cleaning()
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                AccommodationUnitId = unit.Id,
                UserId = cleaner.Id,
                Status = CleaningStatus.InProgress,
                StartedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            };

        private async Task SaveAsync(params Booking[] bookings)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            context.Bookings.AddRange(bookings);
            await context.SaveChangesAsync();
        }

        private async Task SaveAsync(params Cleaning[] cleanings)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            context.Cleanings.AddRange(cleanings);
            await context.SaveChangesAsync();
        }

        private async Task<Accommodation> CreateUnitAsync()
        {
            await using ApplicationDBContext context = Database.CreateContext();
            Accommodation unit = TestData.CreateUnit();
            context.Accommodations.Add(unit);
            await context.SaveChangesAsync();
            return unit;
        }

        private async Task<User> CreateCleanerAsync()
        {
            await using ApplicationDBContext context = Database.CreateContext();
            User cleaner = new User()
            {
                Id = Guid.NewGuid(),
                FullName = "Sam Schoonmaker",
                Email = $"schoonmaker.{Guid.NewGuid():N}@example.nl",
                PasswordHash = "hash",
                Role = UserRole.Schoonmaker,
                CreatedAt = DateTime.UtcNow,
            };
            context.Users.Add(cleaner);
            await context.SaveChangesAsync();
            return cleaner;
        }
    }
}
