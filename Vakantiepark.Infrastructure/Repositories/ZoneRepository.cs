using Microsoft.EntityFrameworkCore;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class ZoneRepository : Repository<Zone>, IZoneRepository
    {
        public ZoneRepository(ApplicationDBContext context) : base(context)
        {
        }

        public async Task<Zone?> GetByNameIncludingDeletedAsync(string name, AccommodationCategory category)
            => await Set.FirstOrDefaultAsync(zone => zone.Category == category && zone.Name.ToLower() == name.ToLower());
    }
}
