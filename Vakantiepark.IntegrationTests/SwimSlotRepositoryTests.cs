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

        [Fact]
        public async Task CancelReservationAsync_AllowsBookingAnotherSlot()
        {
            DateOnly date = new DateOnly(2027, 7, 14);
            Accommodation unit = TestData.CreateUnit();
            Booking booking = TestData.CreateBooking(unit.Id, date, date.AddDays(2));
            List<SwimSlot> slots = CreateSlots(date);

            await using (ApplicationDBContext setup = Database.CreateContext())
            {
                setup.Accommodations.Add(unit);
                setup.Bookings.Add(booking);
                await new SwimSlotRepository(setup).TryAddRangeAsync(slots);
                await setup.SaveChangesAsync();
            }

            SwimSlot firstSlot = slots[0];
            SwimSlot secondSlot = slots[1];
            Guid reservationId = Guid.NewGuid();

            await using (ApplicationDBContext reserveContext = Database.CreateContext())
            {
                SwimReservationAttempt result = await new SwimSlotRepository(reserveContext).TryAddReservationAsync(new SwimReservation
                {
                    Id = reservationId,
                    SwimSlotId = firstSlot.Id,
                    BookingId = booking.Id,
                    NumberOfPeople = 2,
                });
                Assert.Equal(SwimReservationAttempt.Created, result);
            }

            await using (ApplicationDBContext cancelContext = Database.CreateContext())
            {
                Repository<SwimReservation> reservations = new Repository<SwimReservation>(cancelContext);
                SwimReservation reservation = (await reservations.GetByIdAsync(reservationId))!;
                await reservations.DeleteAsync(reservation);
            }

            await using (ApplicationDBContext rebookContext = Database.CreateContext())
            {
                SwimReservationAttempt result = await new SwimSlotRepository(rebookContext).TryAddReservationAsync(new SwimReservation
                {
                    Id = Guid.NewGuid(),
                    SwimSlotId = secondSlot.Id,
                    BookingId = booking.Id,
                    NumberOfPeople = 2,
                });
                Assert.Equal(SwimReservationAttempt.Created, result);
            }

            await using ApplicationDBContext readContext = Database.CreateContext();
            List<SwimSlot> storedSlots = await new SwimSlotRepository(readContext).GetByDateWithReservationsAsync(date);
            Assert.Empty(storedSlots[0].Reservations);
            Assert.Single(storedSlots[1].Reservations);
        }

        [Fact]
        public async Task TryAddReservationAsync_LimitsTotalPeoplePerBookingPerDay_AndSerializesConcurrentSlots()
        {
            DateOnly date = new DateOnly(2027, 7, 15);
            Accommodation firstUnit = TestData.CreateUnit();
            Accommodation secondUnit = TestData.CreateUnit();
            Booking splitBooking = TestData.CreateBooking(firstUnit.Id, date, date.AddDays(2));
            Booking concurrentBooking = TestData.CreateBooking(secondUnit.Id, date, date.AddDays(2));
            splitBooking.NumberOfGuests = 4;
            concurrentBooking.NumberOfGuests = 4;
            List<SwimSlot> slots = CreateSlots(date);
            slots.Add(new SwimSlot
            {
                Id = Guid.NewGuid(),
                Date = date,
                StartTime = new TimeOnly(12, 0),
                EndTime = new TimeOnly(13, 30),
                Capacity = 80,
            });

            await using (ApplicationDBContext setup = Database.CreateContext())
            {
                setup.Accommodations.AddRange(firstUnit, secondUnit);
                setup.Bookings.AddRange(splitBooking, concurrentBooking);
                await new SwimSlotRepository(setup).TryAddRangeAsync(slots);
            }

            Assert.Equal(SwimReservationAttempt.Created, await ReserveAsync(splitBooking.Id, slots[0].Id, 2));
            Assert.Equal(SwimReservationAttempt.Created, await ReserveAsync(splitBooking.Id, slots[1].Id, 2));
            Assert.Equal(SwimReservationAttempt.DailyLimitReached, await ReserveAsync(splitBooking.Id, slots[2].Id, 1));

            Task<SwimReservationAttempt> firstConcurrent = ReserveAsync(concurrentBooking.Id, slots[0].Id, 3);
            Task<SwimReservationAttempt> secondConcurrent = ReserveAsync(concurrentBooking.Id, slots[1].Id, 3);
            SwimReservationAttempt[] concurrentResults = await Task.WhenAll(firstConcurrent, secondConcurrent);

            Assert.Single(concurrentResults, result => result == SwimReservationAttempt.Created);
            Assert.Single(concurrentResults, result => result == SwimReservationAttempt.DailyLimitReached);

            await using ApplicationDBContext readContext = Database.CreateContext();
            List<SwimSlot> storedSlots = await new SwimSlotRepository(readContext).GetByDateWithReservationsAsync(date);
            Assert.Equal(4, storedSlots.SelectMany(slot => slot.Reservations)
                .Where(reservation => reservation.BookingId == splitBooking.Id)
                .Sum(reservation => reservation.NumberOfPeople));
            Assert.Equal(3, storedSlots.SelectMany(slot => slot.Reservations)
                .Where(reservation => reservation.BookingId == concurrentBooking.Id)
                .Sum(reservation => reservation.NumberOfPeople));

            async Task<SwimReservationAttempt> ReserveAsync(Guid bookingId, Guid slotId, int numberOfPeople)
            {
                await using ApplicationDBContext context = Database.CreateContext();
                return await new SwimSlotRepository(context).TryAddReservationAsync(new SwimReservation
                {
                    Id = Guid.NewGuid(),
                    SwimSlotId = slotId,
                    BookingId = bookingId,
                    NumberOfPeople = numberOfPeople,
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
