using Vakantiepark.Domain.Entities;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Repositories;

namespace Vakantiepark.IntegrationTests
{
    // US-48: which stay left the unit last before an arrival, to know whether the unit was cleaned since.
    public class PreviousDepartureTests : IClassFixture<PostgresFixture>
    {
        private static readonly DateOnly Arrival = new DateOnly(2032, 5, 14);

        private readonly PostgresFixture Database;

        public PreviousDepartureTests(PostgresFixture database)
        {
            Database = database;
        }

        [Fact]
        public async Task GetPreviousDepartureAsync_ReturnsLatestStayThatLeftOnOrBeforeArrival()
        {
            Accommodation unit = await CreateUnitAsync();
            Accommodation otherUnit = await CreateUnitAsync();
            Booking older = TestData.CreateBooking(unit.Id, Arrival.AddDays(-20), Arrival.AddDays(-13));
            Booking latest = TestData.CreateBooking(unit.Id, Arrival.AddDays(-7), Arrival);
            Booking cancelled = TestData.CreateBooking(unit.Id, Arrival.AddDays(-3), Arrival, x => x.DeletedAt = DateTime.UtcNow);
            Booking elsewhere = TestData.CreateBooking(otherUnit.Id, Arrival.AddDays(-2), Arrival);
            Booking arriving = TestData.CreateBooking(unit.Id, Arrival, Arrival.AddDays(7));
            await SaveAsync(older, latest, elsewhere, arriving);
            await SaveAsync(cancelled);

            await using ApplicationDBContext context = Database.CreateContext();
            Booking? previous = await new BookingRepository(context).GetPreviousDepartureAsync(unit.Id, Arrival, arriving.Id);

            Assert.Equal(latest.Id, previous?.Id);
        }

        [Fact]
        public async Task GetPreviousDepartureAsync_NobodyStayedBefore_ReturnsNull()
        {
            Accommodation unit = await CreateUnitAsync();
            Booking arriving = TestData.CreateBooking(unit.Id, Arrival, Arrival.AddDays(7));
            await SaveAsync(arriving);

            await using ApplicationDBContext context = Database.CreateContext();
            Assert.Null(await new BookingRepository(context).GetPreviousDepartureAsync(unit.Id, Arrival, arriving.Id));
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
