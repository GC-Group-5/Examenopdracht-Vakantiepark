using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class SwimReservationRepository : Repository<SwimReservation>, ISwimReservationRepository
    {
        public SwimReservationRepository(ApplicationDBContext context)
            : base(context) { }

        public async Task<Dictionary<Guid, int>> GetReservedPlacesBySlotAsync(List<Guid> swimSlotIds)
            => await Active()
                .Where(x => swimSlotIds.Contains(x.SwimSlotId))
                .GroupBy(x => x.SwimSlotId)
                .Select(group => new { SwimSlotId = group.Key, Places = group.Sum(x => x.NumberOfPeople) })
                .ToDictionaryAsync(slot => slot.SwimSlotId, slot => slot.Places);

        public async Task<int> GetReservedPlacesForBookingOnAsync(Guid bookingId, DateOnly date)
            => await Set
                .Where(x => x.DeletedAt == null && x.BookingId == bookingId && x.SwimSlot.Date == date)
                .SumAsync(x => x.NumberOfPeople);

        // Active(): a cancelled booking keeps its reservations as history, but its guest is not emailed again.
        public async Task<List<SwimReservation>> GetActiveBySlotIdsAsync(List<Guid> swimSlotIds)
            => await Active()
                .Include(x => x.SwimSlot)
                .Include(x => x.Booking)
                .Where(x => swimSlotIds.Contains(x.SwimSlotId))
                .OrderBy(x => x.SwimSlot.Date)
                .ThenBy(x => x.SwimSlot.StartTime)
                .ToListAsync();

        public async Task<List<SwimReservation>> GetBySlotIdsWithBookingAsync(List<Guid> swimSlotIds)
            => await Active()
                .AsNoTracking()
                .Where(x => swimSlotIds.Contains(x.SwimSlotId))
                .Include(x => x.Booking)
                .OrderBy(x => x.Booking.Name)
                .ToListAsync();

        public async Task<SwimReservation?> GetByIdWithDetailsAsync(Guid id)
            => await Active()
                .Include(x => x.Booking)
                .Include(x => x.SwimSlot)
                .SingleOrDefaultAsync(x => x.Id == id);

        // Only the reservation's own columns are saved: the booking and slot loaded with it stay as they are.
        public async Task CancelAsync(SwimReservation reservation)
        {
            DateTime now = DateTime.UtcNow;
            reservation.DeletedAt = now;
            reservation.UpdatedAt = now;
            await Context.SaveChangesAsync();
        }

        public async Task<List<SwimReservation>> GetByBookingWithSlotAsync(Guid bookingId)
            => await Active()
                .AsNoTracking()
                .Where(x => x.BookingId == bookingId)
                .Include(x => x.SwimSlot)
                .OrderBy(x => x.SwimSlot.Date)
                .ThenBy(x => x.SwimSlot.StartTime)
                .ToListAsync();

        // The guest keeps his own places while moving, so the target day's limit counts the moving
        // reservation only when it lands on a different day.
        public async Task<SwimReservationResult> TryMoveAsync(SwimReservation reservation, Guid targetSwimSlotId, int maxPlacesPerDay)
        {
            await using IDbContextTransaction transaction = await Context.Database.BeginTransactionAsync();

            // Same lock order as TryReserveAsync: booking first, slot second, so two moves never deadlock.
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM bookings WHERE id = {reservation.BookingId} FOR UPDATE");
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM swim_slots WHERE id = {targetSwimSlotId} FOR UPDATE");

            SwimSlot target = await Context.SwimSlots.SingleAsync(x => x.Id == targetSwimSlotId);
            int reservedInTarget = await Active()
                .Where(x => x.SwimSlotId == target.Id)
                .SumAsync(x => x.NumberOfPeople);
            if (reservedInTarget + reservation.NumberOfPeople > target.Capacity)
                return SwimReservationResult.SlotFull;

            if (reservation.SwimSlot.Date != target.Date
                && await GetReservedPlacesForBookingOnAsync(reservation.BookingId, target.Date) + reservation.NumberOfPeople > maxPlacesPerDay)
                return SwimReservationResult.DailyLimitReached;

            reservation.SwimSlotId = target.Id;
            reservation.UpdatedAt = DateTime.UtcNow;
            await Context.SaveChangesAsync();
            await transaction.CommitAsync();
            return SwimReservationResult.Moved;
        }

        public async Task<SwimReservationResult> TryReserveAsync(SwimReservation reservation, int maxPlacesPerDay)
        {
            await using IDbContextTransaction transaction = await Context.Database.BeginTransactionAsync();

            // Booking first, slot second, always in this order: a second request waits here until the first is
            // saved, and two requests never hold each other's lock (no deadlock).
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM bookings WHERE id = {reservation.BookingId} FOR UPDATE");
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM swim_slots WHERE id = {reservation.SwimSlotId} FOR UPDATE");

            SwimSlot slot = await Context.SwimSlots.SingleAsync(x => x.Id == reservation.SwimSlotId);
            int reservedInSlot = await Active()
                .Where(x => x.SwimSlotId == slot.Id)
                .SumAsync(x => x.NumberOfPeople);
            if (reservedInSlot + reservation.NumberOfPeople > slot.Capacity)
                return SwimReservationResult.SlotFull;

            if (await GetReservedPlacesForBookingOnAsync(reservation.BookingId, slot.Date) + reservation.NumberOfPeople > maxPlacesPerDay)
                return SwimReservationResult.DailyLimitReached;

            // A booking has one reservation per slot, so the overview shows the guest once with all his places.
            SwimReservation? existing = await Set
                .SingleOrDefaultAsync(x => x.DeletedAt == null && x.BookingId == reservation.BookingId && x.SwimSlotId == slot.Id);
            if (existing is null)
            {
                await AddAsync(reservation);
            }
            else
            {
                existing.NumberOfPeople += reservation.NumberOfPeople;
                await UpdateAsync(existing);
            }

            await transaction.CommitAsync();
            return SwimReservationResult.Reserved;
        }

        // The places of a cancelled booking are free again (US-12), even though its reservations are kept as history.
        private IQueryable<SwimReservation> Active()
            => Set.Where(x => x.DeletedAt == null && x.Booking.DeletedAt == null);
    }
}
