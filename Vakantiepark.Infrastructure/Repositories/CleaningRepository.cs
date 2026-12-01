using Microsoft.EntityFrameworkCore;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class CleaningRepository : Repository<Cleaning>, ICleaningRepository
    {
        public CleaningRepository(ApplicationDBContext context)
            : base(context) { }

        public async Task<List<Cleaning>> GetByBookingIdsAsync(List<Guid> bookingIds)
            => await Set
                .AsNoTracking()
                .Where(x => x.DeletedAt == null && bookingIds.Contains(x.BookingId))
                .Include(x => x.User)
                .ToListAsync();

        public async Task<Cleaning?> GetByBookingIdAsync(Guid bookingId)
            => await Set
                .Include(x => x.User)
                .SingleOrDefaultAsync(x => x.DeletedAt == null && x.BookingId == bookingId);

        public async Task<List<Cleaning>> GetFinishedBetweenAsync(DateTime from, DateTime until)
            => await Set
                .AsNoTracking()
                .Where(x => x.DeletedAt == null && x.Status == CleaningStatus.Clean && x.FinishedAt >= from && x.FinishedAt < until)
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Type)
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Zone)
                .Include(x => x.User)
                .OrderByDescending(x => x.FinishedAt)
                .ToListAsync();
    }
}
