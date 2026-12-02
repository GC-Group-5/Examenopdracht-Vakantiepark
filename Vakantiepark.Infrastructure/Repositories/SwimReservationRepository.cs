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
            => await Set
                .Where(x => x.DeletedAt == null && swimSlotIds.Contains(x.SwimSlotId))
                .GroupBy(x => x.SwimSlotId)
                .Select(group => new { SwimSlotId = group.Key, Places = group.Sum(x => x.NumberOfPeople) })
                .ToDictionaryAsync(slot => slot.SwimSlotId, slot => slot.Places);

        public async Task<int> GetReservedPlacesForBookingOnAsync(Guid bookingId, DateOnly date)
            => await Set
                .Where(x => x.DeletedAt == null && x.BookingId == bookingId && x.SwimSlot.Date == date)
                .SumAsync(x => x.NumberOfPeople);

        public async Task<List<SwimReservation>> GetActiveBySlotIdsAsync(List<Guid> swimSlotIds)
            => await Set
                .Include(x => x.SwimSlot)
                .Include(x => x.Booking)
                .Where(x => x.DeletedAt == null && swimSlotIds.Contains(x.SwimSlotId))
                .OrderBy(x => x.SwimSlot.Date)
                .ThenBy(x => x.SwimSlot.StartTime)
                .ToListAsync();

        public async Task<SwimReservationResult> TryReserveAsync(SwimReservation reservation, int maxPlacesPerDay)
        {
            await using IDbContextTransaction transaction = await Context.Database.BeginTransactionAsync();

            // Booking first, slot second, always in this order: a second request waits here until the first is
            // saved, and two requests never hold each other's lock (no deadlock).
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM bookings WHERE id = {reservation.BookingId} FOR UPDATE");
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM swim_slots WHERE id = {reservation.SwimSlotId} FOR UPDATE");

            SwimSlot slot = await Context.SwimSlots.SingleAsync(x => x.Id == reservation.SwimSlotId);
            int reservedInSlot = await Set
                .Where(x => x.DeletedAt == null && x.SwimSlotId == slot.Id)
                .SumAsync(x => x.NumberOfPeople);
            if (reservedInSlot + reservation.NumberOfPeople > slot.Capacity)
                return SwimReservationResult.SlotFull;

            if (await GetReservedPlacesForBookingOnAsync(reservation.BookingId, slot.Date) + reservation.NumberOfPeople > maxPlacesPerDay)
                return SwimReservationResult.DailyLimitReached;

            reservation.CreatedAt = DateTime.UtcNow;
            Set.Add(reservation);
            await Context.SaveChangesAsync();
            await transaction.CommitAsync();
            return SwimReservationResult.Reserved;
        }
    }
}
