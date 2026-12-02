using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class Repository<TEntity> : IRepository<TEntity> where TEntity : class, IEntity
    {
        protected readonly ApplicationDBContext Context;
        protected readonly DbSet<TEntity> Set;

        public Repository(ApplicationDBContext context)
        {
            Context = context;
            Set = Context.Set<TEntity>();
        }

        public async Task<IEnumerable<TEntity>> GetAllAsync()
            => await Set
                .Where(x => x.DeletedAt == null)
                .ToListAsync();

        public async Task<TEntity?> GetByIdAsync(Guid id)
            => await Set.SingleOrDefaultAsync(x => x.Id == id && x.DeletedAt == null);

        public async Task<TEntity> AddAsync(TEntity entity)
        {
            entity.CreatedAt = DateTime.UtcNow;
            Set.Add(entity);
            await Context.SaveChangesAsync();
            return entity;
        }

        public async Task AddRangeAsync(List<TEntity> entities)
        {
            // A CreatedAt that is already set is kept, so a demo booking shows the day it was booked.
            DateTime now = DateTime.UtcNow;
            foreach (TEntity entity in entities.Where(entity => entity.CreatedAt == default))
                entity.CreatedAt = now;

            Set.AddRange(entities);
            await Context.SaveChangesAsync();
        }

        public async Task UpdateAsync(TEntity entity)
        {
            entity.UpdatedAt = DateTime.UtcNow;
            Set.Update(entity);
            await Context.SaveChangesAsync();
        }

        public async Task DeleteAsync(TEntity entity)
        {
            entity.DeletedAt = DateTime.UtcNow;
            Set.Update(entity);
            await Context.SaveChangesAsync();
        }
    }
}
