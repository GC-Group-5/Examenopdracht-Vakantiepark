using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Paging;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface IUserRepository : IRepository<User>
    {
        Task<User?> GetByEmailAsync(string email);

        // US-29: one page of staff accounts by name, blocked accounts included.
        Task<PagedResult<User>> GetPageAsync(int page, int pageSize);
    }
}
