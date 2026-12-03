using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Infrastructure.Persistence;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Filters;
using Vakantiepark.Domain.Paging;
using Vakantiepark.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Vakantiepark.Infrastructure.Repositories
{
    public class BookingRepository : Repository<Booking>, IBookingRepository
    {
        public BookingRepository(ApplicationDBContext context)
            : base(context) { }

        public async Task<Booking?> GetByBookingNumberAsync(string bookingNumber)
            => await Set.SingleOrDefaultAsync(x => x.BookingNumber == bookingNumber && x.DeletedAt == null);

        // Deleted bookings keep their number in the unique index, so they count too.
        public async Task<bool> ExistsByBookingNumberIncludingDeletedAsync(string bookingNumber)
            => await Set.AnyAsync(x => x.BookingNumber == bookingNumber);

        // The exclusion constraint (migration AddBookingOverlapConstraint) rejects a booking that
        // overlaps another one for the same unit, even when two requests passed the availability
        // check at the same moment. The rejected booking and its guests are detached, so the
        // caller can try the next free unit with a fresh booking.
        public async Task<bool> TryAddAsync(Booking booking)
        {
            try
            {
                await AddAsync(booking);
                return true;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
            {
                foreach (BookingGuest guest in booking.Guests)
                    Context.Entry(guest).State = EntityState.Detached;
                Context.Entry(booking).State = EntityState.Detached;
                return false;
            }
        }

        public async Task<List<Guid>> GetUnitIdsWithOverlappingBookingAsync(List<Guid> unitIds, DateOnly arrivalDate, DateOnly departureDate, Guid? excludedBookingId = null)
            => await Overlapping(unitIds, arrivalDate, departureDate)
                .Where(x => excludedBookingId == null || x.Id != excludedBookingId)
                .Select(x => x.AccommodationUnitId)
                .Distinct()
                .ToListAsync();

        public async Task<List<Booking>> GetByUnitIdInPeriodAsync(Guid unitId, DateOnly startDate, DateOnly endDate)
            => await Overlapping([unitId], startDate, endDate)
                .AsNoTracking()
                .OrderBy(x => x.ArrivalDate)
                .ToListAsync();

        public async Task<List<Booking>> GetInPeriodAsync(DateOnly startDate, DateOnly endDate)
            => await Set
                .AsNoTracking()
                .Where(x => x.DeletedAt == null && x.ArrivalDate < endDate && x.DepartureDate > startDate)
                .ToListAsync();

        public async Task<bool> HasAnyWithEmailDomainIncludingDeletedAsync(string emailDomain)
            => await Set.AnyAsync(x => x.Email.EndsWith("@" + emailDomain));

        public async Task<Booking?> GetByAccessTokenAsync(string accessToken)
            => await WithDetails()
                .SingleOrDefaultAsync(x => x.AccessToken == accessToken);

        public async Task<Booking?> GetByIdWithDetailsAsync(Guid id)
            => await WithDetails()
                .SingleOrDefaultAsync(x => x.Id == id);

        // A cancelled booking keeps its row (status "Geannuleerd"); deleted_at frees the unit,
        // because the overlap constraint only counts bookings where deleted_at is null.
        public async Task CheckOutAsync(Booking booking)
        {
            booking.UpdatedAt = DateTime.UtcNow;
            await Context.SaveChangesAsync();
        }

        public async Task CheckInAsync(Booking booking)
        {
            booking.UpdatedAt = DateTime.UtcNow;
            await Context.SaveChangesAsync();
        }

        public async Task<Booking?> GetPreviousDepartureAsync(Guid unitId, DateOnly arrivalDate, Guid excludedBookingId)
            => await Set
                .AsNoTracking()
                .Where(x => x.DeletedAt == null
                    && x.AccommodationUnitId == unitId
                    && x.Id != excludedBookingId
                    && x.DepartureDate <= arrivalDate)
                .OrderByDescending(x => x.DepartureDate)
                .FirstOrDefaultAsync();

        public async Task AddPaymentAsync(Booking booking, Payment payment)
        {
            DateTime now = DateTime.UtcNow;
            payment.CreatedAt = now;
            booking.Payments.Add(payment);
            booking.UpdatedAt = now;
            await Context.SaveChangesAsync();
        }

        public async Task CancelAsync(Booking booking, decimal cancellationFee)
        {
            booking.CancellationFee = cancellationFee;
            booking.Status = BookingState.Cancelled;
            booking.DeletedAt = DateTime.UtcNow;
            booking.UpdatedAt = DateTime.UtcNow;
            await Context.SaveChangesAsync();
        }

        // Saves a changed booking and replaces the fellow travellers (the main booker stays).
        // When the overlap constraint refuses it, nothing is saved and the booking stays as it was.
        public async Task<bool> TryUpdateAsync(Booking booking, List<BookingGuest> coTravellers)
        {
            List<BookingGuest> oldCoTravellers = booking.Guests.Where(guest => !guest.IsMainBooker).ToList();
            foreach (BookingGuest guest in oldCoTravellers)
            {
                booking.Guests.Remove(guest);
                Context.Set<BookingGuest>().Remove(guest);
            }

            foreach (BookingGuest guest in coTravellers)
                booking.Guests.Add(guest);

            booking.UpdatedAt = DateTime.UtcNow;

            try
            {
                await Context.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
            {
                Context.ChangeTracker.Clear();
                return false;
            }
        }

        public async Task<PagedResult<Booking>> SearchAsync(BookingSearchFilter filter, DateOnly today, int page, int pageSize)
        {
            IQueryable<Booking> query = Set.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                string pattern = $"%{EscapeLikePattern(filter.Search.Trim())}%";
                query = query.Where(x => EF.Functions.ILike(x.BookingNumber, pattern)
                    || EF.Functions.ILike(x.Name, pattern)
                    || EF.Functions.ILike(x.Email, pattern));
            }

            // The departure day counts as a day in the period: the guest is still there that morning.
            if (filter.From is DateOnly from)
                query = query.Where(x => x.DepartureDate >= from);

            if (filter.To is DateOnly to)
                query = query.Where(x => x.ArrivalDate <= to);

            if (!string.IsNullOrWhiteSpace(filter.AccommodationTypeSlug))
            {
                string slug = filter.AccommodationTypeSlug.Trim().ToLowerInvariant();
                query = query.Where(x => x.AccommodationUnit.Type.Slug == slug);
            }

            // Cancelled bookings also have DeletedAt; the stored status says the same since US-46.
            if (filter.State is BookingState state)
                query = query.Where(x => x.Status == state);

            // Paying on the due date itself is still on time.
            if (filter.DepositLate == true)
                query = query.Where(x => x.Status == BookingState.AwaitingDeposit && x.DepositDueDate < today);
            else if (filter.DepositLate == false)
                query = query.Where(x => x.Status == BookingState.AwaitingDeposit && x.DepositDueDate >= today);

            return await query
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Type)
                .OrderByDescending(x => x.ArrivalDate)
                .ThenBy(x => x.BookingNumber)
                .ToPagedResultAsync(page, pageSize);
        }

        // The night of the date: a guest who leaves that day no longer counts.
        public async Task<List<Booking>> GetStayingOnDateAsync(List<Guid> unitIds, DateOnly date)
            => await Overlapping(unitIds, date, date.AddDays(1))
                .AsNoTracking()
                .ToListAsync();

        public async Task<List<Booking>> GetArrivingOrDepartingOnAsync(DateOnly date)
            => await Set
                .AsNoTracking()
                .Where(x => x.DeletedAt == null && (x.ArrivalDate == date || x.DepartureDate == date))
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Type)
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Zone)
                .ToListAsync();

        // % and _ typed by a staff member are searched literally, not as wildcards.
        private static string EscapeLikePattern(string text)
            => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        // Active bookings of these units with at least one night in the period. Departure dates are
        // exclusive: a guest may arrive on the day the previous guest leaves.
        private IQueryable<Booking> Overlapping(List<Guid> unitIds, DateOnly arrivalDate, DateOnly departureDate)
            => Set
                .Where(x => x.DeletedAt == null)
                .Where(x => unitIds.Contains(x.AccommodationUnitId))
                .Where(x => x.ArrivalDate < departureDate && x.DepartureDate > arrivalDate);

        // Split into one query per collection: guests, changes and payments joined in one query would
        // repeat every row once per combination.
        private IQueryable<Booking> WithDetails()
            => Set
                .AsSplitQuery()
                .Include(x => x.Guests)
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Type)
                .Include(x => x.AccommodationUnit).ThenInclude(x => x.Zone)
                .Include(x => x.Changes).ThenInclude(x => x.User)
                .Include(x => x.Payments).ThenInclude(x => x.User)
                .Include(x => x.CreatedBy);
    }
}
