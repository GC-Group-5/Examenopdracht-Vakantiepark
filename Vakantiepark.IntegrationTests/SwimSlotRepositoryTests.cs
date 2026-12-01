using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Repositories;

namespace Vakantiepark.IntegrationTests
{
    // US-22: the first guest to open a day stores its slots; two guests at the same moment must not store the day twice.
    public class SwimSlotRepositoryTests : IClassFixture<PostgresFixture>
    {
        private readonly PostgresFixture Database;

        public SwimSlotRepositoryTests(PostgresFixture database)
        {
            Database = database;
        }

        [Fact]
        public async Task TryAddRangeAsync_DayStoredByAnotherRequest_ReturnsFalseAndKeepsOneSetOfSlots()
        {
            DateOnly date = new DateOnly(2027, 7, 13);
            await using ApplicationDBContext first = Database.CreateContext();
            await using ApplicationDBContext second = Database.CreateContext();

            bool firstAdded = await new SwimSlotRepository(first).TryAddRangeAsync(CreateSlots(date));
            bool secondAdded = await new SwimSlotRepository(second).TryAddRangeAsync(CreateSlots(date));

            await using ApplicationDBContext context = Database.CreateContext();
            List<SwimSlot> stored = await new SwimSlotRepository(context).GetByDateAsync(date);
            Assert.True(firstAdded);
            Assert.False(secondAdded);
            Assert.Equal(2, stored.Count);
        }

        [Fact]
        public async Task TryAddReservationAsync_ConcurrentRequestsDoNotExceedCapacity_AndCapacityChangesAreVisible()
        {
            DateOnly date = new DateOnly(2027, 7, 12);
            Accommodation firstUnit = TestData.CreateUnit();
            Accommodation secondUnit = TestData.CreateUnit();
            Accommodation thirdUnit = TestData.CreateUnit();
            Booking firstBooking = TestData.CreateBooking(firstUnit.Id, date, date.AddDays(2));
            Booking secondBooking = TestData.CreateBooking(secondUnit.Id, date, date.AddDays(2));
            Booking thirdBooking = TestData.CreateBooking(thirdUnit.Id, date, date.AddDays(2));
            SwimSlot slot = new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = date,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(10, 30),
                Capacity = 3,
                CreatedAt = DateTime.UtcNow,
            };

            await using (ApplicationDBContext setup = Database.CreateContext())
            {
                setup.Accommodations.AddRange(firstUnit, secondUnit, thirdUnit);
                setup.Bookings.AddRange(firstBooking, secondBooking, thirdBooking);
                setup.SwimSlots.Add(slot);
                await setup.SaveChangesAsync();
            }

            Task<SwimReservationAttempt> firstAttempt = ReserveAsync(firstBooking.Id);
            Task<SwimReservationAttempt> secondAttempt = ReserveAsync(secondBooking.Id);
            SwimReservationAttempt[] attempts = await Task.WhenAll(firstAttempt, secondAttempt);

            Assert.Single(attempts, attempt => attempt == SwimReservationAttempt.Created);
            Assert.Single(attempts, attempt => attempt == SwimReservationAttempt.CapacityReached);

            await using ApplicationDBContext updateContext = Database.CreateContext();
            int? occupiedPeople = await new SwimSlotRepository(updateContext).UpdateCapacityAsync(slot.Id, 1, "Onderhoud");

            Assert.Equal(2, occupiedPeople);

            await using ApplicationDBContext readContext = Database.CreateContext();
            SwimSlot stored = Assert.Single(await new SwimSlotRepository(readContext).GetByDateWithReservationsAsync(date));
            Assert.Equal(1, stored.Capacity);
            Assert.Equal("Onderhoud", stored.CapacityChangeReason);
            Assert.Single(stored.Reservations);
            Assert.Equal(2, stored.Reservations[0].NumberOfPeople);
            Guid reservedBookingId = stored.Reservations[0].BookingId;

            SwimReservationAttempt afterCapacityChange = await ReserveAsync(thirdBooking.Id);
            Assert.Equal(SwimReservationAttempt.CapacityReached, afterCapacityChange);

            await using ApplicationDBContext bookingContext = Database.CreateContext();
            Booking bookingToChange = (await new BookingRepository(bookingContext).GetByIdWithDetailsAsync(reservedBookingId))!;
            bookingToChange.ArrivalDate = date.AddDays(1);
            bookingToChange.DepartureDate = date.AddDays(3);
            bool bookingUpdated = await new BookingRepository(bookingContext).TryUpdateAsync(bookingToChange, []);

            Assert.True(bookingUpdated);

            await using ApplicationDBContext finalContext = Database.CreateContext();
            SwimSlot updatedSlot = Assert.Single(await new SwimSlotRepository(finalContext).GetByDateWithReservationsAsync(date));
            Assert.Empty(updatedSlot.Reservations);

            async Task<SwimReservationAttempt> ReserveAsync(Guid bookingId)
            {
                await using ApplicationDBContext context = Database.CreateContext();
                return await new SwimSlotRepository(context).TryAddReservationAsync(new SwimReservation
                {
                    Id = Guid.NewGuid(),
                    SwimSlotId = slot.Id,
                    BookingId = bookingId,
                    NumberOfPeople = 2,
                });
            }
        }

        private static List<SwimSlot> CreateSlots(DateOnly date) =>
        [
            new SwimSlot { Id = Guid.NewGuid(), Date = date, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Capacity = 80 },
            new SwimSlot { Id = Guid.NewGuid(), Date = date, StartTime = new TimeOnly(10, 30), EndTime = new TimeOnly(12, 0), Capacity = 80 },
        ];
    }
}
