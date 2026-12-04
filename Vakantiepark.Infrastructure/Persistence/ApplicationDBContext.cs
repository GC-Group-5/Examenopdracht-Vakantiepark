using Vakantiepark.Infrastructure.Persistence.Configurations;
using Vakantiepark.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Vakantiepark.Infrastructure.Persistence
{
    public class ApplicationDBContext : DbContext
    {
        public DbSet<AccommodationType> AccommodationTypes => Set<AccommodationType>();
        public DbSet<Accommodation> Accommodations => Set<Accommodation>();
        public DbSet<Zone> Zones => Set<Zone>();
        public DbSet<Feature> Features => Set<Feature>();
        public DbSet<FeatureOption> FeatureOptions => Set<FeatureOption>();
        public DbSet<AccommodationFeature> AccommodationFeatures => Set<AccommodationFeature>();

        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<BookingGuest> BookingGuests => Set<BookingGuest>();

        public DbSet<BookingChange> BookingChanges => Set<BookingChange>();

        public DbSet<ParkSettings> ParkSettings => Set<ParkSettings>();
        public DbSet<TouristTaxRate> TouristTaxRates => Set<TouristTaxRate>();
        public DbSet<PetFeeRate> PetFeeRates => Set<PetFeeRate>();
        public DbSet<Season> Seasons => Set<Season>();
        public DbSet<MaintenancePeriod> MaintenancePeriods => Set<MaintenancePeriod>();
        public DbSet<AccommodationTypePrice> AccommodationTypePrices => Set<AccommodationTypePrice>();
        public DbSet<User> Users => Set<User>();
        public DbSet<TrustedDevice> TrustedDevices => Set<TrustedDevice>();
        public DbSet<ParkFacility> ParkFacilities => Set<ParkFacility>();
        public DbSet<FacilityOpeningTime> FacilityOpeningTimes => Set<FacilityOpeningTime>();
        public DbSet<Cleaning> Cleanings => Set<Cleaning>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<SwimSlot> SwimSlots => Set<SwimSlot>();
        public DbSet<SwimReservation> SwimReservations => Set<SwimReservation>();
        public DbSet<PoolWeekdaySchedule> PoolWeekdaySchedules => Set<PoolWeekdaySchedule>();
        public DbSet<PoolScheduleException> PoolScheduleExceptions => Set<PoolScheduleException>();

        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options)
            : base(options) { }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Needed for the exclusion constraint that blocks overlapping bookings of one unit.
            builder.HasPostgresExtension("btree_gist");

            builder.Entity<AccommodationType>(options => options.Configure());
            builder.Entity<Accommodation>(options => options.Configure());
            builder.Entity<Zone>(options => options.Configure());
            builder.Entity<Feature>(options => options.Configure());
            builder.Entity<FeatureOption>(options => options.Configure());
            builder.Entity<AccommodationFeature>(options => options.Configure());
            builder.Entity<Booking>(options => options.Configure());
            builder.Entity<BookingGuest>(options => options.Configure());
            builder.Entity<BookingChange>(options => options.Configure());
            builder.Entity<ParkSettings>(options => options.Configure());
            builder.Entity<TouristTaxRate>(options => options.Configure());
            builder.Entity<PetFeeRate>(options => options.Configure());
            builder.Entity<Season>(options => options.Configure());
            builder.Entity<MaintenancePeriod>(options => options.Configure());
            builder.Entity<AccommodationTypePrice>(options => options.Configure());
            builder.Entity<User>(options => options.Configure());
            builder.Entity<TrustedDevice>(options => options.Configure());
            builder.Entity<ParkFacility>(options => options.Configure());
            builder.Entity<FacilityOpeningTime>(options => options.Configure());
            builder.Entity<Cleaning>(options => options.Configure());
            builder.Entity<Payment>(options => options.Configure());
            builder.Entity<SwimSlot>(options => options.Configure());
            builder.Entity<SwimReservation>(options => options.Configure());
            builder.Entity<PoolWeekdaySchedule>(options => options.Configure());
            builder.Entity<PoolScheduleException>(options => options.Configure());
        }
    }
}
