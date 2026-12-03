using Microsoft.EntityFrameworkCore;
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

        // US-12/US-25: the places of a cancelled booking are free again and it no longer shows in the overview.
        [Fact]
        public async Task CancelledBooking_PlacesAreFreeAndNotListed()
        {
            SwimSlot slot = await CreateSlotAsync(new DateOnly(2027, 7, 15), capacity: 4);
            Booking cancelled = await CreateBookingAsync(numberOfGuests: 4);
            Booking other = await CreateBookingAsync(numberOfGuests: 4);
            Assert.Equal(SwimReservationResult.Reserved, await ReserveAsync(cancelled, slot, 4));
            await using (ApplicationDBContext context = Database.CreateContext())
            {
                Booking stored = await context.Bookings.SingleAsync(x => x.Id == cancelled.Id);
                stored.DeletedAt = DateTime.UtcNow;
                await context.SaveChangesAsync();
            }

            SwimReservationResult result = await ReserveAsync(other, slot, 4);

            Assert.Equal(SwimReservationResult.Reserved, result);
            await using ApplicationDBContext readContext = Database.CreateContext();
            SwimReservation listed = Assert.Single(await new SwimReservationRepository(readContext).GetBySlotIdsWithBookingAsync([slot.Id]));
            Assert.Equal(other.BookingNumber, listed.Booking.BookingNumber);
        }

        // US-25: cancelling saves only the reservation and frees its places at once.
        // US-58: closing a day lists and emails only guests whose booking still stands.
        [Fact]
        public async Task GetActiveBySlotIdsAsync_CancelledBooking_IsLeftOut()
        {
            SwimSlot slot = await CreateSlotAsync(new DateOnly(2027, 7, 17), capacity: 80, startTime: new TimeOnly(19, 30));
            Booking cancelled = await CreateBookingAsync(numberOfGuests: 2);
            Booking active = await CreateBookingAsync(numberOfGuests: 2);
            Assert.Equal(SwimReservationResult.Reserved, await ReserveAsync(cancelled, slot, 2));
            Assert.Equal(SwimReservationResult.Reserved, await ReserveAsync(active, slot, 2));
            await using (ApplicationDBContext context = Database.CreateContext())
            {
                Booking stored = await context.Bookings.SingleAsync(x => x.Id == cancelled.Id);
                stored.DeletedAt = DateTime.UtcNow;
                await context.SaveChangesAsync();
            }

            await using ApplicationDBContext readContext = Database.CreateContext();
            List<SwimReservation> reservations = await new SwimReservationRepository(readContext).GetActiveBySlotIdsAsync([slot.Id]);

            Assert.Equal(active.Id, Assert.Single(reservations).BookingId);
        }

        [Fact]
        public async Task CancelAsync_FreesThePlacesForAnotherBooking()
        {
            SwimSlot slot = await CreateSlotAsync(new DateOnly(2027, 7, 16), capacity: 4);
            Booking first = await CreateBookingAsync(numberOfGuests: 4);
            Booking second = await CreateBookingAsync(numberOfGuests: 4);
            Assert.Equal(SwimReservationResult.Reserved, await ReserveAsync(first, slot, 4));

            await using (ApplicationDBContext context = Database.CreateContext())
            {
                SwimReservationRepository repository = new SwimReservationRepository(context);
                SwimReservation reservation = Assert.Single(await repository.GetBySlotIdsWithBookingAsync([slot.Id]));
                SwimReservation tracked = (await repository.GetByIdWithDetailsAsync(reservation.Id))!;
                await repository.CancelAsync(tracked);
            }

            Assert.Equal(0, await ReservedInSlotAsync(slot));
            Assert.Equal(SwimReservationResult.Reserved, await ReserveAsync(second, slot, 4));
        }

        // US-24: two guests move into the last places of a block at the same moment.
        [Fact]
        public async Task TryMoveAsync_TwoGuestsMoveIntoTheLastPlacesAtTheSameTime_ExactlyOneSucceeds()
        {
            DateOnly date = new DateOnly(2027, 7, 15);
            SwimSlot morning = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(9, 0));
            SwimSlot afternoon = await CreateSlotAsync(date, capacity: 4, startTime: new TimeOnly(15, 0));
            Booking first = await CreateBookingAsync(numberOfGuests: 4);
            Booking second = await CreateBookingAsync(numberOfGuests: 4);
            Guid firstReservation = await CreateReservationAsync(first, morning, 3);
            Guid secondReservation = await CreateReservationAsync(second, morning, 3);

            SwimReservationResult[] results = await Task.WhenAll(
                MoveAsync(firstReservation, afternoon, first.NumberOfGuests),
                MoveAsync(secondReservation, afternoon, second.NumberOfGuests));

            Assert.Equal(1, results.Count(result => result == SwimReservationResult.Moved));
            Assert.Equal(1, results.Count(result => result == SwimReservationResult.SlotFull));
            Assert.Equal(3, await ReservedInSlotAsync(afternoon));
            Assert.Equal(3, await ReservedInSlotAsync(morning));
        }

        // US-24: moving within the same day keeps the guest's own places; they do not count twice.
        [Fact]
        public async Task TryMoveAsync_SameDay_DoesNotCountItsOwnPlacesTwice()
        {
            DateOnly date = new DateOnly(2027, 7, 12);
            SwimSlot morning = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(9, 0));
            SwimSlot afternoon = await CreateSlotAsync(date, capacity: 80, startTime: new TimeOnly(15, 0));
            Booking booking = await CreateBookingAsync(numberOfGuests: 4);
            Guid reservation = await CreateReservationAsync(booking, morning, 4);

            SwimReservationResult result = await MoveAsync(reservation, afternoon, booking.NumberOfGuests);

            Assert.Equal(SwimReservationResult.Moved, result);
            Assert.Equal(0, await ReservedInSlotAsync(morning));
            Assert.Equal(4, await ReservedInSlotAsync(afternoon));
        }

        // #146: the reception adding places for a guest who already reserved shows him once in the overview.
        [Fact]
        public async Task TryReserveAsync_SameBookingInTheSameSlotAgain_AddsThePlacesToTheExistingReservation()
        {
            SwimSlot slot = await CreateSlotAsync(new DateOnly(2027, 7, 16), capacity: 80, startTime: new TimeOnly(18, 0));
            Booking booking = await CreateBookingAsync(numberOfGuests: 4);

            SwimReservationResult first = await ReserveAsync(booking, slot, 2);
            SwimReservationResult second = await ReserveAsync(booking, slot, 1);

            Assert.Equal(SwimReservationResult.Reserved, first);
            Assert.Equal(SwimReservationResult.Reserved, second);
            await using ApplicationDBContext context = Database.CreateContext();
            SwimReservation reservation = await context.SwimReservations.SingleAsync(x => x.SwimSlotId == slot.Id);
            Assert.Equal(3, reservation.NumberOfPeople);
            Assert.NotNull(reservation.UpdatedAt);
        }

        // US-24: moving to another day counts against that day's limit, and nothing changes when it is refused.
        [Fact]
        public async Task TryMoveAsync_AnotherDayAlreadyFull_DailyLimitReachedAndNothingMoves()
        {
            SwimSlot monday = await CreateSlotAsync(new DateOnly(2027, 7, 13), capacity: 80, startTime: new TimeOnly(12, 0));
            SwimSlot tuesday = await CreateSlotAsync(new DateOnly(2027, 7, 14), capacity: 80, startTime: new TimeOnly(12, 0));
            SwimSlot tuesdayAfternoon = await CreateSlotAsync(new DateOnly(2027, 7, 14), capacity: 80, startTime: new TimeOnly(13, 30));
            Booking booking = await CreateBookingAsync(numberOfGuests: 4);
            Guid reservation = await CreateReservationAsync(booking, monday, 2);
            await CreateReservationAsync(booking, tuesday, 3);

            SwimReservationResult result = await MoveAsync(reservation, tuesdayAfternoon, booking.NumberOfGuests);

            Assert.Equal(SwimReservationResult.DailyLimitReached, result);
            Assert.Equal(2, await ReservedInSlotAsync(monday));
            Assert.Equal(0, await ReservedInSlotAsync(tuesdayAfternoon));
        }

        private async Task<Guid> CreateReservationAsync(Booking booking, SwimSlot slot, int numberOfPeople)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            SwimReservation reservation = new SwimReservation()
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                SwimSlotId = slot.Id,
                NumberOfPeople = numberOfPeople,
            };

            Assert.Equal(SwimReservationResult.Reserved, await new SwimReservationRepository(context).TryReserveAsync(reservation, booking.NumberOfGuests));
            return reservation.Id;
        }

        // A new context, like a separate request; the reservation is loaded the way the service does.
        private async Task<SwimReservationResult> MoveAsync(Guid reservationId, SwimSlot target, int maxPlacesPerDay)
        {
            await using ApplicationDBContext context = Database.CreateContext();
            SwimReservationRepository repository = new SwimReservationRepository(context);
            SwimReservation reservation = (await repository.GetByIdWithDetailsAsync(reservationId))!;

            return await repository.TryMoveAsync(reservation, target.Id, maxPlacesPerDay);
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
