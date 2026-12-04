using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface IZoneRepository : IRepository<Zone>
    {
        /// <summary>
        /// US-31: the zone with this name (case-insensitive) in this category, also when it was deleted,
        /// because the name stays unique in the database after a delete.
        /// </summary>
        Task<Zone?> GetByNameIncludingDeletedAsync(string name, AccommodationCategory category);
    }
}
