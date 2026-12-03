using Vakantiepark.Domain.Entities;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Repositories;

namespace Vakantiepark.IntegrationTests
{
    // US-26: the queries the demo data relies on to run only once and to leave bookings made by hand free.
    public class DemoDataQueryTests : IClassFixture<PostgresFixture>
    {
        private static readonly DateOnly Start = new DateOnly(2033, 3, 1);

        private readonly PostgresFixture Database;

        public DemoDataQueryTests(PostgresFixture database)
        {
            Database = database;
        }

        [Fact]
        public async Task GetInPeriodAsync_OnlyActiveBookingsThatOverlapThePeriod()
        {
            Accommodation unit = await CreateUnitAsync();
            Accommodation otherUnit = await CreateUnitAsync();
            Booking inside = TestData.CreateBooking(unit.Id, Start.AddDays(2), Start.AddDays(5));
            Booking leavesOnFirstDay = TestData.CreateBooking(unit.Id, Start.AddDays(-4), Start);
            Booking otherUnitOverlapping = TestData.CreateBooking(otherUnit.Id, Start.AddDays(-1), Start.AddDays(1));
            Booking cancelled = TestData.CreateBooking(unit.Id, Start.AddDays(6), Start.AddDays(8), x => x.DeletedAt = DateTime.UtcNow);
            Booking after = TestData.CreateBooking(unit.Id, Start.AddDays(10), Start.AddDays(12));
            await SaveAsync(inside, leavesOnFirstDay, otherUnitOverlapping, cancelled, after);

            await using ApplicationDBContext context = Database.CreateContext();
            List<Booking> bookings = await new BookingRepository(context).GetInPeriodAsync(Start, Start.AddDays(10));

            Assert.Equal(new[] { inside.Id, otherUnitOverlapping.Id }.Order(), bookings.Select(booking => booking.Id).Order());
        }

        [Fact]
        public async Task HasAnyWithEmailDomainIncludingDeletedAsync_CancelledDemoBooking_StillCounts()
        {
            Accommodation unit = await CreateUnitAsync();
            await SaveAsync(TestData.CreateBooking(unit.Id, Start.AddDays(20), Start.AddDays(22), x =>
            {
                x.Email = "jan.devries.1@demo-test.example";
                x.DeletedAt = DateTime.UtcNow;
            }));

            await using ApplicationDBContext context = Database.CreateContext();
            BookingRepository repository = new BookingRepository(context);

            Assert.True(await repository.HasAnyWithEmailDomainIncludingDeletedAsync("demo-test.example"));
            Assert.False(await repository.HasAnyWithEmailDomainIncludingDeletedAsync("test.example"));
        }

        private async Task SaveAsync(params Booking[] bookings)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            context.Bookings.AddRange(bookings);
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
    }
}
