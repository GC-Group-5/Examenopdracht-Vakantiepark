using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Infrastructure.Extensions;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Paging;
using Microsoft.EntityFrameworkCore;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class UserRepository : Repository<User>, IUserRepository
    {
        public UserRepository(ApplicationDBContext context)
            : base(context) { }

        // Emails are stored lowercased, so the caller passes a normalised address.
        public async Task<User?> GetByEmailAsync(string email)
            => await Set.SingleOrDefaultAsync(x => x.Email == email && x.DeletedAt == null);

        public async Task<PagedResult<User>> GetPageAsync(int page, int pageSize)
            => await Set
                .AsNoTracking()
                .Where(x => x.DeletedAt == null)
                .OrderBy(x => x.FullName)
                .ThenBy(x => x.Email)
                .ToPagedResultAsync(page, pageSize);
    }
}
