using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Filters;
using Vakantiepark.Domain.Paging;

namespace Vakantiepark.Domain.Interfaces.Repositories
{
    public interface IBookingRepository : IRepository<Booking>
    {
        Task<Booking?> GetByBookingNumberAsync(string bookingNumber);
        Task<bool> ExistsByBookingNumberIncludingDeletedAsync(string bookingNumber);
        Task<bool> TryAddAsync(Booking booking);

        // US-12: when a booking is changed it is left out, otherwise a guest who shifts his stay would block himself.
        Task<List<Guid>> GetUnitIdsWithOverlappingBookingAsync(List<Guid> unitIds, DateOnly arrivalDate, DateOnly departureDate, Guid? excludedBookingId = null);

        Task<List<Booking>> GetByUnitIdInPeriodAsync(Guid unitId, DateOnly startDate, DateOnly endDate);

        // US-26: the active bookings of all units that overlap this period.
        Task<List<Booking>> GetInPeriodAsync(DateOnly startDate, DateOnly endDate);

        // US-26: whether the demo bookings are already there; cancelled ones count too.
        Task<bool> HasAnyWithEmailDomainIncludingDeletedAsync(string emailDomain);
        Task<Booking?> GetByAccessTokenAsync(string accessToken);
        Task<Booking?> GetByIdWithDetailsAsync(Guid id);
        Task CancelAsync(Booking booking, decimal cancellationFee);

        // US-49: saves the tracked booking after check-out, together with its new log line.
        Task CheckOutAsync(Booking booking);

        // US-48: saves the new status and log line of a check-in.
        Task CheckInAsync(Booking booking);

        // US-48: the last stay that left the unit on or before this arrival, to see whether the unit was cleaned since.
        Task<Booking?> GetPreviousDepartureAsync(Guid unitId, DateOnly arrivalDate, Guid excludedBookingId);

        // US-47: saves a new payment together with the booking's new status and log line.
        Task AddPaymentAsync(Booking booking, Payment payment);

        Task<bool> TryUpdateAsync(Booking booking, List<BookingGuest> coTravellers);

        // US-13: one page of the reservations overview. Cancelled bookings are included;
        // today decides which bookings count as completed.
        Task<PagedResult<Booking>> SearchAsync(BookingSearchFilter filter, DateOnly today, int page, int pageSize);

        // US-16: the active bookings of these units whose stay includes the night of this date.
        Task<List<Booking>> GetStayingOnDateAsync(List<Guid> unitIds, DateOnly date);

        // US-15: the bookings that arrive or depart on this day, with unit, type and zone. Cancelled ones are left out.
        Task<List<Booking>> GetArrivingOrDepartingOnAsync(DateOnly date);
    }
}
