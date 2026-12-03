using Vakantiepark.Domain.Entities;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    // US-28: facilities are read and written together with their opening times.
    public interface IParkFacilityRepository : IRepository<ParkFacility>
    {
        Task<List<ParkFacility>> GetAllWithOpeningTimesAsync();
        Task<ParkFacility?> GetWithOpeningTimesAsync(Guid id);
    }
}
