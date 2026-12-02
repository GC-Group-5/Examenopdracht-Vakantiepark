using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Repositories;

namespace Vakantiepark.IntegrationTests
{
    // US-23: the capacity of a slot and the daily limit of a booking hold, also when guests reserve at the
    // same moment. Tested against a real PostgreSQL, because only the row locks there make this safe.
    public class SwimReservationRepositoryTests : IClassFixture<PostgresFixture>
    {
        private readonly PostgresFixture Database;

        public SwimReservationRepositoryTests(PostgresFixture database)
        {
            Database = database;
        }

        [Fact]
        public async Task TryReserveAsync_TwoBookingsForTheLastPlacesAtTheSameTime_ExactlyOneSucceeds()
        {
            SwimSlot slot = await CreateSlotAsync(new DateOnly(2027, 7, 12), capacity: 4);
            Booking first = await CreateBookingAsync(numberOfGuests: 4);
            Booking second = await CreateBookingAsync(numberOfGuests: 4);

            SwimReservationResult[] results = await ReserveAtTheSameTimeAsync(
                (first, slot, 3),
                (second, slot, 3));

            Assert.Equal(1, results.Count(result => result == SwimReservationResult.Reserved));
            Assert.Equal(1, results.Count(result => result == SwimReservationResult.SlotFull));
            Assert.Equal(3, await ReservedInSlotAsync(slot));
        }

        [Fact]
        public async Task TryReserveAsync_OneBookingInTwoSlotsOfADayAtTheSameTime_StaysWithinTheDailyLimit()
        {
            DateOnly date = new DateOnly(2027, 7, 13);
            SwimSlot morning = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(9, 0));
            SwimSlot afternoon = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(15, 0));
            Booking booking = await CreateBookingAsync(numberOfGuests: 4);

            SwimReservationResult[] results = await ReserveAtTheSameTimeAsync(
                (booking, morning, 3),
                (booking, afternoon, 3));

            Assert.Equal(1, results.Count(result => result == SwimReservationResult.Reserved));
            Assert.Equal(1, results.Count(result => result == SwimReservationResult.DailyLimitReached));
        }

        [Fact]
        public async Task TryReserveAsync_PlacesSpreadOverTheDay_AllowedUpToTheNumberOfGuests()
        {
            DateOnly date = new DateOnly(2027, 7, 14);
            SwimSlot morning = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(9, 0));
            SwimSlot afternoon = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(15, 0));
            Booking booking = await CreateBookingAsync(numberOfGuests: 4);

            SwimReservationResult morningResult = await ReserveAsync(booking, morning, 2);
            SwimReservationResult afternoonResult = await ReserveAsync(booking, afternoon, 2);
            SwimReservationResult oneTooMany = await ReserveAsync(booking, afternoon, 1);

            Assert.Equal(SwimReservationResult.Reserved, morningResult);
            Assert.Equal(SwimReservationResult.Reserved, afternoonResult);
            Assert.Equal(SwimReservationResult.DailyLimitReached, oneTooMany);
        }

        // Every call is a new context, just like two separate requests.
        private async Task<SwimReservationResult[]> ReserveAtTheSameTimeAsync(params (Booking Booking, SwimSlot Slot, int NumberOfPeople)[] requests)
            => await Task.WhenAll(requests.Select(request => ReserveAsync(request.Booking, request.Slot, request.NumberOfPeople)));

        private async Task<SwimReservationResult> ReserveAsync(Booking booking, SwimSlot slot, int numberOfPeople)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            SwimReservation reservation = new SwimReservation()
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                SwimSlotId = slot.Id,
                NumberOfPeople = numberOfPeople,
            };

            return await new SwimReservationRepository(context).TryReserveAsync(reservation, booking.NumberOfGuests);
        }

        private async Task<int> ReservedInSlotAsync(SwimSlot slot)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            Dictionary<Guid, int> reserved = await new SwimReservationRepository(context).GetReservedPlacesBySlotAsync([slot.Id]);
            return reserved.GetValueOrDefault(slot.Id);
        }

        // Every test gets its own unit, so bookings of different tests never overlap.
        private async Task<Booking> CreateBookingAsync(int numberOfGuests)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            Accommodation unit = TestData.CreateUnit();
            Booking booking = TestData.CreateBooking(unit.Id, new DateOnly(2027, 7, 10), new DateOnly(2027, 7, 17), x => x.NumberOfGuests = numberOfGuests);
            context.Accommodations.Add(unit);
            context.Bookings.Add(booking);
            await context.SaveChangesAsync();
            return booking;
        }

        private async Task<SwimSlot> CreateSlotAsync(DateOnly date, int capacity, TimeOnly? startTime = null)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            TimeOnly start = startTime ?? new TimeOnly(10, 30);
            SwimSlot slot = new SwimSlot()
            {
                Id = Guid.NewGuid(),
                Date = date,
                StartTime = start,
                EndTime = start.AddMinutes(90),
                Capacity = capacity,
                CreatedAt = DateTime.UtcNow,
            };
            context.SwimSlots.Add(slot);
            await context.SaveChangesAsync();
            return slot;
        }
    }
}
