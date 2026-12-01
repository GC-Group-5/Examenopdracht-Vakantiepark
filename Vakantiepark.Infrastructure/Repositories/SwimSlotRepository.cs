using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class SwimSlotRepository : Repository<SwimSlot>, ISwimSlotRepository
    {
        public SwimSlotRepository(ApplicationDBContext context)
            : base(context) { }

        public async Task<List<SwimSlot>> GetByDateAsync(DateOnly date)
            => await Set
                .Where(x => x.Date == date && x.DeletedAt == null)
                .OrderBy(x => x.StartTime)
                .ToListAsync();

        public async Task<List<SwimSlot>> GetByDateWithReservationsAsync(DateOnly date)
            => await Set
                .AsNoTracking()
                .Where(x => x.Date == date && x.DeletedAt == null)
                .Include(x => x.Reservations.Where(reservation =>
                    reservation.DeletedAt == null && reservation.Booking.DeletedAt == null))
                .ThenInclude(reservation => reservation.Booking)
                .OrderBy(x => x.StartTime)
                .ToListAsync();

        public async Task<SwimReservation?> GetReservationWithDetailsAsync(Guid reservationId)
            => await Context.SwimReservations
                .Include(reservation => reservation.Booking)
                .Include(reservation => reservation.SwimSlot)
                .SingleOrDefaultAsync(reservation => reservation.Id == reservationId
                    && reservation.DeletedAt == null
                    && reservation.Booking.DeletedAt == null);

        public async Task<int?> UpdateCapacityAsync(Guid slotId, int capacity, string reason)
        {
            await using IDbContextTransaction transaction = await Context.Database.BeginTransactionAsync();
            SwimSlot? slot = await LockSlotAsync(slotId);

            if (slot is null)
                return null;

            int occupiedPeople = await Context.SwimReservations
                .Where(reservation => reservation.SwimSlotId == slotId
                    && reservation.DeletedAt == null
                    && reservation.Booking.DeletedAt == null)
                .SumAsync(reservation => (int?)reservation.NumberOfPeople) ?? 0;

            slot.Capacity = capacity;
            slot.CapacityChangeReason = reason;
            slot.UpdatedAt = DateTime.UtcNow;
            await Context.SaveChangesAsync();
            await transaction.CommitAsync();

            return occupiedPeople;
        }

        public async Task<SwimReservationAttempt> TryAddReservationAsync(SwimReservation reservation)
        {
            await using IDbContextTransaction transaction = await Context.Database.BeginTransactionAsync();
            SwimSlot? slot = await LockSlotAsync(reservation.SwimSlotId);

            if (slot is null)
                return SwimReservationAttempt.SlotNotFound;

            Booking? booking = await Context.Bookings
                .FromSqlInterpolated($"SELECT * FROM bookings WHERE id = {reservation.BookingId} AND deleted_at IS NULL FOR UPDATE")
                .AsNoTracking()
                .SingleOrDefaultAsync();
            if (booking is null)
                return SwimReservationAttempt.BookingNotFound;

            bool alreadyReserved = await Context.SwimReservations
                .AnyAsync(existing => existing.SwimSlotId == reservation.SwimSlotId
                    && existing.BookingId == reservation.BookingId
                    && existing.DeletedAt == null);
            if (alreadyReserved)
                return SwimReservationAttempt.AlreadyReserved;

            int occupiedPeople = await Context.SwimReservations
                .Where(existing => existing.SwimSlotId == reservation.SwimSlotId
                    && existing.DeletedAt == null
                    && existing.Booking.DeletedAt == null)
                .SumAsync(existing => (int?)existing.NumberOfPeople) ?? 0;
            if (occupiedPeople + reservation.NumberOfPeople > slot.Capacity)
                return SwimReservationAttempt.CapacityReached;

            int dailyBookedPeople = await Context.SwimReservations
                .Where(existing => existing.BookingId == reservation.BookingId
                    && existing.SwimSlot.Date == slot.Date
                    && existing.DeletedAt == null
                    && existing.Booking.DeletedAt == null)
                .SumAsync(existing => (int?)existing.NumberOfPeople) ?? 0;
            if (dailyBookedPeople + reservation.NumberOfPeople > booking.NumberOfGuests)
                return SwimReservationAttempt.DailyLimitReached;

            reservation.CreatedAt = DateTime.UtcNow;
            Context.SwimReservations.Add(reservation);
            await Context.SaveChangesAsync();
            await transaction.CommitAsync();

            return SwimReservationAttempt.Created;
        }

        public async Task<bool> TryAddRangeAsync(List<SwimSlot> slots)
        {
            DateTime now = DateTime.UtcNow;
            foreach (SwimSlot slot in slots)
                slot.CreatedAt = now;

            try
            {
                Set.AddRange(slots);
                await Context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                foreach (SwimSlot slot in slots)
                    Context.Entry(slot).State = EntityState.Detached;
                return false;
            }
        }

        private async Task<SwimSlot?> LockSlotAsync(Guid slotId)
            => await Set
                .FromSqlInterpolated($"SELECT * FROM swim_slots WHERE id = {slotId} AND deleted_at IS NULL FOR UPDATE")
                .SingleOrDefaultAsync();
    }
}
