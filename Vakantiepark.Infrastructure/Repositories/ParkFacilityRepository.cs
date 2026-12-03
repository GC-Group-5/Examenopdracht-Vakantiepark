using Microsoft.EntityFrameworkCore;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class ParkFacilityRepository : Repository<ParkFacility>, IParkFacilityRepository
    {
        public ParkFacilityRepository(ApplicationDBContext context) : base(context)
        {
        }

        public async Task<List<ParkFacility>> GetAllWithOpeningTimesAsync()
            => await Set
                .Where(facility => facility.DeletedAt == null)
                .Include(facility => facility.OpeningTimes)
                .ToListAsync();

        public async Task<ParkFacility?> GetWithOpeningTimesAsync(Guid id)
            => await Set
                .Where(facility => facility.DeletedAt == null)
                .Include(facility => facility.OpeningTimes)
                .SingleOrDefaultAsync(facility => facility.Id == id);
    }
}
