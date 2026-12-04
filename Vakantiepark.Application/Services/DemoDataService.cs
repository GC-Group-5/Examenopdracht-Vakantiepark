using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Domain.Constants;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Booking;
using Vakantiepark.Shared.DTOs.Price;

namespace Vakantiepark.Application.Services
{
    // US-26: about a year of bookings around today, in every status, so the whole flow can be shown.
    // This is an Application service and not an Infrastructure seeder, because every booking needs the
    // real price rules. It runs once (the demo guests share one email domain) and never plans a stay
    // on top of a booking that was made by hand, so it also works on a database that is already in use.
    public class DemoDataService : IDemoDataService
    {
        public const string EmailDomain = "gast.example";

        // A fixed seed: every developer gets the same demo, shifted to the day they first start the app.
        private const int RandomSeed = 26;
        private const int DaysBack = 45;
        private const int DaysAhead = 280;

        // The chance that a stay starts on a free day; the park is full in the summer and quieter further ahead.
        private const double HighSeasonChance = 0.9;
        private const double HolidayChance = 0.6;
        private const double PastChance = 0.35;
        private const double NextWeeksChance = 0.45;
        private const double NextMonthsChance = 0.2;
        private const double LaterChance = 0.06;
        private const int NextWeeksDays = 21;
        private const int NextMonthsDays = 90;

        private const double CancelChance = 0.06;
        private const double PhoneBookingChance = 0.1;
        private const double PetChance = 0.15;
        private const double FamilyChance = 0.55;
        private const double SingleGuestChance = 0.1;
        private const double UnnamedTravellersChance = 0.25;
        private const double CheckedOutTodayChance = 0.3;
        private const double LateDepositChance = 0.2;
        private const double EarlyDepositChance = 0.4;
        private const double DamageChance = 0.05;
        private const decimal DamageAmount = 100m;
        private const int MaxLeadDays = 150;
        private const int UnitsInMaintenance = 2;
        private const int MaintenanceDaysBefore = 3;
        private const int MaintenanceDaysAfter = 4;
        private const int SwimDays = 3;
        private const double SwimChance = 0.4;

        // The block that fills up: mid-afternoon, or the last one of the day when that has already started.
        private static readonly TimeOnly FullSlotStart = new TimeOnly(15, 0);

        private static readonly string[] FirstNames = ["Jan", "Sanne", "Pieter", "Lotte", "Daan", "Emma", "Bram", "Fleur", "Thijs", "Noor", "Ruben", "Iris", "Lars", "Femke", "Joost", "Anouk", "Sem", "Eva", "Tim", "Lisa", "Koen", "Sophie", "Bas", "Maud", "Niels", "Julia", "Stijn", "Lieke", "Wouter", "Romy"];
        private static readonly string[] ChildNames = ["Mila", "Finn", "Tess", "Luuk", "Zoë", "Milan", "Saar", "Jesse", "Lynn", "Levi", "Nina", "Ties", "Elin", "Noah", "Fenna", "Siem"];
        private static readonly string[] LastNames = ["de Vries", "Jansen", "van Dijk", "Bakker", "Visser", "Smit", "Meijer", "de Boer", "Mulder", "de Groot", "Bos", "Vos", "Peters", "Hendriks", "van Leeuwen", "Dekker", "Brouwer", "de Wit", "Dijkstra", "Smits", "de Graaf", "van der Meer", "Kok", "Jacobs", "Willems", "Schouten", "van den Berg", "Huisman", "Kuipers", "Postma"];

        private readonly IAccommodationUnitRepository AccommodationUnitRepository;
        private readonly IBookingRepository BookingRepository;
        private readonly IRepository<Season> SeasonRepository;
        private readonly IRepository<AccommodationTypePrice> PriceRepository;
        private readonly IRepository<TouristTaxRate> TouristTaxRateRepository;
        private readonly IRepository<PetFeeRate> PetFeeRateRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly IRepository<MaintenancePeriod> MaintenancePeriodRepository;
        private readonly IUserRepository UserRepository;
        private readonly ICleaningRepository CleaningRepository;
        private readonly ISwimSlotRepository SwimSlotRepository;
        private readonly ISwimReservationRepository SwimReservationRepository;
        private readonly IRepository<PoolWeekdaySchedule> WeekdayRepository;
        private readonly IRepository<PoolScheduleException> ExceptionRepository;
        private readonly IBookingNumberGenerator BookingNumberGenerator;
        private readonly TimeProvider TimeProvider;

        public DemoDataService(
            IAccommodationUnitRepository accommodationUnitRepository,
            IBookingRepository bookingRepository,
            IRepository<Season> seasonRepository,
            IRepository<AccommodationTypePrice> priceRepository,
            IRepository<TouristTaxRate> touristTaxRateRepository,
            IRepository<PetFeeRate> petFeeRateRepository,
            IRepository<ParkSettings> parkSettingsRepository,
            IRepository<MaintenancePeriod> maintenancePeriodRepository,
            IUserRepository userRepository,
            ICleaningRepository cleaningRepository,
            ISwimSlotRepository swimSlotRepository,
            ISwimReservationRepository swimReservationRepository,
            IRepository<PoolWeekdaySchedule> weekdayRepository,
            IRepository<PoolScheduleException> exceptionRepository,
            IBookingNumberGenerator bookingNumberGenerator,
            TimeProvider timeProvider)
        {
            AccommodationUnitRepository = accommodationUnitRepository;
            BookingRepository = bookingRepository;
            SeasonRepository = seasonRepository;
            PriceRepository = priceRepository;
            TouristTaxRateRepository = touristTaxRateRepository;
            PetFeeRateRepository = petFeeRateRepository;
            ParkSettingsRepository = parkSettingsRepository;
            MaintenancePeriodRepository = maintenancePeriodRepository;
            UserRepository = userRepository;
            CleaningRepository = cleaningRepository;
            SwimSlotRepository = swimSlotRepository;
            SwimReservationRepository = swimReservationRepository;
            WeekdayRepository = weekdayRepository;
            ExceptionRepository = exceptionRepository;
            BookingNumberGenerator = bookingNumberGenerator;
            TimeProvider = timeProvider;
        }

        public async Task SeedAsync()
        {
            if (await BookingRepository.HasAnyWithEmailDomainIncludingDeletedAsync(EmailDomain))
                return;

            DemoContext demo = await LoadAsync();
            List<MaintenancePeriod> maintenance = PlanCurrentMaintenance(demo);
            List<Booking> bookings = PlanBookings(demo, maintenance);
            List<Cleaning> cleanings = [];
            foreach (Booking booking in bookings)
                ApplyHistory(demo, booking, cleanings);

            maintenance.AddRange(PlanMaintenanceWithBooking(demo, bookings));

            await BookingRepository.AddRangeAsync(bookings);
            await MaintenancePeriodRepository.AddRangeAsync(maintenance);
            await CleaningRepository.AddRangeAsync(cleanings);
            await SeedSwimmingAsync(demo, bookings);
        }

        private async Task<DemoContext> LoadAsync()
        {
            DateOnly today = TimeProvider.GetToday();
            List<User> staff = (await UserRepository.GetPageAsync(1, PagedRequest.MaximumPageSize)).Items;
            List<Season> seasons = (await SeasonRepository.GetAllAsync()).ToList();
            List<AccommodationTypePrice> prices = (await PriceRepository.GetAllAsync()).ToList();
            ParkSettings settings = (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

            return new DemoContext()
            {
                Today = today,
                ParkNow = TimeProvider.GetParkNow(),
                Random = new Random(RandomSeed),
                Units = await AccommodationUnitRepository.GetAllWithDetailsAsync(),
                Seasons = seasons,
                Prices = prices,
                TaxRates = (await TouristTaxRateRepository.GetAllAsync()).ToList(),
                PetFeeRates = (await PetFeeRateRepository.GetAllAsync()).ToList(),
                Settings = settings,
                // US-58: demo swim blocks follow the pool schedule, so closed days get no blocks.
                PoolRules = PoolRules.From(settings, await WeekdayRepository.GetAllAsync(), await ExceptionRepository.GetAllAsync()),
                ExistingBookings = await BookingRepository.GetInPeriodAsync(today.AddDays(-DaysBack), today.AddDays(DaysAhead)),
                Receptionist = staff.FirstOrDefault(user => user.Role == UserRole.Medewerker)
                    ?? throw new InvalidOperationException("Voor de demodata is een account met de rol Medewerker nodig."),
                Cleaner = staff.FirstOrDefault(user => user.Role == UserRole.Schoonmaker)
                    ?? throw new InvalidOperationException("Voor de demodata is een account met de rol Schoonmaker nodig."),
            };
        }

        // A few units are out of service right now, so the occupancy overview shows all three statuses.
        private static List<MaintenancePeriod> PlanCurrentMaintenance(DemoContext demo)
            => demo.Units
                .Where((unit, index) => index % Math.Max(1, demo.Units.Count / UnitsInMaintenance) == 1)
                .Select(unit => new MaintenancePeriod()
                {
                    AccommodationUnitId = unit.Id,
                    StartDate = demo.Today.AddDays(-MaintenanceDaysBefore),
                    EndDate = demo.Today.AddDays(MaintenanceDaysAfter),
                    Reason = MaintenanceReason.Maintenance,
                    Note = "Groot onderhoud: nieuwe keuken.",
                })
                .ToList();

        // A technical problem that starts during a coming stay, so reception sees 'actie nodig' (US-17).
        private static List<MaintenancePeriod> PlanMaintenanceWithBooking(DemoContext demo, List<Booking> bookings)
        {
            Booking? booking = bookings
                .Where(candidate => candidate.DeletedAt is null && candidate.ArrivalDate > demo.Today.AddDays(NextWeeksDays / 3))
                .OrderBy(candidate => candidate.ArrivalDate)
                .FirstOrDefault();

            if (booking is null)
                return [];

            return
            [
                new MaintenancePeriod()
                {
                    AccommodationUnitId = booking.AccommodationUnitId,
                    StartDate = booking.ArrivalDate,
                    EndDate = booking.ArrivalDate.AddDays(1),
                    Reason = MaintenanceReason.TechnicalProblem,
                    Note = "Lekkage in de badkamer.",
                },
            ];
        }

        private List<Booking> PlanBookings(DemoContext demo, List<MaintenancePeriod> maintenance)
        {
            DateOnly start = demo.Today.AddDays(-DaysBack);
            DateOnly end = demo.Today.AddDays(DaysAhead);
            HashSet<string> bookingNumbers = [];
            List<Booking> bookings = [];

            foreach (Accommodation unit in demo.Units)
            {
                List<(DateOnly Start, DateOnly End)> taken = demo.ExistingBookings
                    .Where(booking => booking.AccommodationUnitId == unit.Id)
                    .Select(booking => (booking.ArrivalDate, booking.DepartureDate))
                    .Concat(maintenance
                        .Where(period => period.AccommodationUnitId == unit.Id)
                        .Select(period => (period.StartDate, period.EndDate.AddDays(1))))
                    .ToList();

                DateOnly day = start.AddDays(demo.Random.Next(0, 6));
                while (day < end)
                {
                    if (demo.Random.NextDouble() >= ArrivalChance(demo, day))
                    {
                        day = day.AddDays(demo.Random.Next(1, 4));
                        continue;
                    }

                    if (PlanDeparture(demo, unit, day) is not DateOnly departureDate || departureDate > end)
                    {
                        day = day.AddDays(1);
                        continue;
                    }

                    if (EndOfClash(taken, day, departureDate) is DateOnly freeAgain)
                    {
                        day = freeAgain;
                        continue;
                    }

                    bookings.Add(CreateBooking(demo, unit, day, departureDate, bookingNumbers));
                    day = departureDate.AddDays(IsHighSeason(demo, day) ? 0 : demo.Random.Next(0, 4));
                }
            }

            return bookings;
        }

        // The day a booking made by hand (or maintenance) ends, when it overlaps the planned stay.
        private static DateOnly? EndOfClash(List<(DateOnly Start, DateOnly End)> taken, DateOnly arrival, DateOnly departure)
            => taken
                .Where(period => period.Start < departure && period.End > arrival)
                .Select(period => (DateOnly?)period.End)
                .Max();

        private static double ArrivalChance(DemoContext demo, DateOnly day)
        {
            Season? season = demo.Seasons.FirstOrDefault(candidate => day >= candidate.StartDate && day <= candidate.EndDate);
            int daysAhead = day.DayNumber - demo.Today.DayNumber;

            if (season is { IsHighSeason: true })
                return HighSeasonChance;

            if (season is not null)
                return HolidayChance;

            if (daysAhead < 0)
                return PastChance;

            if (daysAhead < NextWeeksDays)
                return NextWeeksChance;

            return daysAhead < NextMonthsDays ? NextMonthsChance : LaterChance;
        }

        private static bool IsHighSeason(DemoContext demo, DateOnly day)
            => demo.Seasons.Any(season => season.IsHighSeason && day >= season.StartDate && day <= season.EndDate);

        // A week or two in the high season, a short stay otherwise; always within the park's stay rules (US-52).
        private static DateOnly? PlanDeparture(DemoContext demo, Accommodation unit, DateOnly arrival)
        {
            int nights = IsHighSeason(demo, arrival)
                ? (demo.Random.NextDouble() < 0.7 ? 7 : 14)
                : demo.Random.Next(2, unit.Type.Category == AccommodationCategory.CampingPitch ? 6 : 8);

            foreach (int candidate in new[] { nights, demo.Settings.HighSeasonMinimumNights })
            {
                DateOnly departure = arrival.AddDays(candidate);
                if (StayLengthRule.GetMessage(demo.Seasons, demo.Settings, arrival, departure) is null)
                    return departure;
            }

            return null;
        }

        private Booking CreateBooking(DemoContext demo, Accommodation unit, DateOnly arrival, DateOnly departure, HashSet<string> bookingNumbers)
        {
            CreateBookingRequest request = CreateParty(demo, unit, arrival, departure);
            int childrenUnder12 = request.CoTravellers.CountChildrenUnder12(arrival);
            PriceSpecificationResponse price = StayPriceCalculator.Calculate(
                unit.Type, NightPrices(demo, unit.Type), demo.TaxRates, demo.PetFeeRates, demo.Settings, arrival, departure, request.NumberOfGuests, childrenUnder12, request.NumberOfPets);

            string bookingNumber = BookingNumberGenerator.Generate();
            while (!bookingNumbers.Add(bookingNumber))
                bookingNumber = BookingNumberGenerator.Generate();

            int leadDays = demo.Random.Next(1, MaxLeadDays);
            DateOnly bookedOn = arrival.AddDays(-leadDays) < demo.Today ? arrival.AddDays(-leadDays) : demo.Today;

            Booking booking = request.ToEntity(unit.Id, bookingNumber, price, demo.Settings, unit.Type.Category, bookedOn);
            booking.Id = Guid.NewGuid();
            booking.CreatedAt = UtcAt(bookedOn, new TimeOnly(demo.Random.Next(8, 22), demo.Random.Next(0, 60)));
            booking.CreatedByUserId = demo.Random.NextDouble() < PhoneBookingChance ? demo.Receptionist.Id : null;
            demo.BookedOn[booking.Id] = bookedOn;

            return booking;
        }

        private static NightPriceCalculator NightPrices(DemoContext demo, AccommodationType type)
        {
            if (!demo.NightPrices.TryGetValue(type.Id, out NightPriceCalculator? calculator))
            {
                calculator = new NightPriceCalculator(type, demo.Seasons, demo.Prices);
                demo.NightPrices[type.Id] = calculator;
            }

            return calculator;
        }

        // Mostly couples and families; children make the age groups and the tourist tax visible (US-38).
        private static CreateBookingRequest CreateParty(DemoContext demo, Accommodation unit, DateOnly arrival, DateOnly departure)
        {
            Random random = demo.Random;
            int guests = unit.MaxPersons < 2 || random.NextDouble() < SingleGuestChance ? 1 : random.Next(2, unit.MaxPersons + 1);
            int children = guests >= 3 && random.NextDouble() < FamilyChance ? random.Next(1, guests - 1) : 0;
            string firstName = Pick(random, FirstNames);
            string lastName = Pick(random, LastNames);
            int age = random.Next(23, 73);
            bool unnamed = arrival > demo.Today && random.NextDouble() < UnnamedTravellersChance;
            int maxPets = (int)(unit.GetNumber(FeatureKeys.MaxPets) ?? 0m);

            List<TravellerRequest> coTravellers = Enumerable.Range(1, guests - 1)
                .Select(number => unnamed
                    ? new TravellerRequest()
                    : number <= children
                        ? new TravellerRequest() { Name = $"{Pick(random, ChildNames)} {lastName}", BirthDate = BirthDate(random, arrival, random.Next(1, 16)) }
                        : new TravellerRequest() { Name = $"{Pick(random, FirstNames)} {lastName}", BirthDate = BirthDate(random, arrival, Math.Max(18, age + random.Next(-5, 6))) })
                .ToList();

            return new CreateBookingRequest()
            {
                AccommodationTypeSlug = unit.Type.Slug,
                ArrivalDate = arrival,
                DepartureDate = departure,
                NumberOfGuests = guests,
                NumberOfPets = maxPets > 0 && random.NextDouble() < PetChance ? 1 : 0,
                Name = $"{firstName} {lastName}",
                Email = $"{firstName}.{lastName.Replace(" ", string.Empty)}.{demo.NextGuestNumber()}@{EmailDomain}".ToLowerInvariant(),
                PhoneNumber = $"06{random.Next(10000000, 100000000)}",
                BirthDate = BirthDate(random, arrival, age),
                CoTravellers = coTravellers,
            };
        }

        private static DateOnly BirthDate(Random random, DateOnly arrival, int age)
            => arrival.AddYears(-age).AddDays(-random.Next(0, 365));

        private static string Pick(Random random, string[] values)
            => values[random.Next(values.Length)];

        // What has happened to the booking by today: paid, checked in, checked out and cleaned, or cancelled.
        private static void ApplyHistory(DemoContext demo, Booking booking, List<Cleaning> cleanings)
        {
            DateOnly today = demo.Today;
            DateOnly bookedOn = demo.BookedOn[booking.Id];

            if (bookedOn < booking.ArrivalDate && demo.Random.NextDouble() < CancelChance)
            {
                Cancel(demo, booking, bookedOn);
                return;
            }

            if (booking.DepartureDate < today)
            {
                CheckOut(demo, booking, cleanings, booking.DepartureDate);
                return;
            }

            if (booking.ArrivalDate < today)
            {
                bool leftToday = booking.DepartureDate == today && demo.Random.NextDouble() < CheckedOutTodayChance;
                if (leftToday)
                    CheckOut(demo, booking, cleanings, today);
                else
                    CheckIn(demo, booking);

                return;
            }

            bool paid = booking.DepositDueDate < today
                ? demo.Random.NextDouble() >= LateDepositChance
                : demo.Random.NextDouble() < EarlyDepositChance;

            if (paid)
                PayDeposit(demo, booking, bookedOn);
        }

        private static void Cancel(DemoContext demo, Booking booking, DateOnly bookedOn)
        {
            DateOnly lastDay = booking.ArrivalDate.AddDays(-1) < demo.Today ? booking.ArrivalDate.AddDays(-1) : demo.Today;
            DateOnly cancelledOn = bookedOn.AddDays(demo.Random.Next(0, Math.Max(1, lastDay.DayNumber - bookedOn.DayNumber + 1)));

            booking.CancellationFee = CancellationPolicy.CalculateFee(booking, demo.Settings, cancelledOn);
            booking.Status = BookingState.Cancelled;
            booking.DeletedAt = UtcAt(cancelledOn, new TimeOnly(11, 0));
        }

        private static void PayDeposit(DemoContext demo, Booking booking, DateOnly bookedOn)
        {
            DateOnly lastDay = booking.DepositDueDate < demo.Today ? booking.DepositDueDate : demo.Today;
            DateOnly paidOn = lastDay > bookedOn ? bookedOn.AddDays(demo.Random.Next(0, lastDay.DayNumber - bookedOn.DayNumber + 1)) : bookedOn;

            booking.Payments.Add(Payment(demo, booking.Deposit, PaymentKind.Deposit, paidOn));
            booking.Status = BookingState.Confirmed;
        }

        // At check-in reception takes the rest of the price and the security deposit (US-47, US-48).
        private static void CheckIn(DemoContext demo, Booking booking)
        {
            PayDeposit(demo, booking, demo.BookedOn[booking.Id]);
            booking.Payments.Add(Payment(demo, booking.TotalPrice - booking.Deposit, PaymentKind.Remainder, booking.ArrivalDate));
            booking.Payments.Add(Payment(demo, booking.SecurityDeposit, PaymentKind.SecurityDeposit, booking.ArrivalDate));
            booking.Status = BookingState.CheckedIn;
        }

        // A stay that has ended; the unit was cleaned the same day, unless the guest only just left (US-32, US-49).
        private static void CheckOut(DemoContext demo, Booking booking, List<Cleaning> cleanings, DateOnly checkedOutOn)
        {
            CheckIn(demo, booking);
            booking.Status = BookingState.CheckedOut;
            booking.KeysReturned = true;
            booking.SecurityDepositReturned = demo.Random.NextDouble() < DamageChance
                ? booking.SecurityDeposit - DamageAmount
                : booking.SecurityDeposit;

            if (checkedOutOn == demo.Today)
                return;

            cleanings.Add(new Cleaning()
            {
                BookingId = booking.Id,
                AccommodationUnitId = booking.AccommodationUnitId,
                Status = CleaningStatus.Clean,
                StartedAt = UtcAt(checkedOutOn, new TimeOnly(10, 30)),
                FinishedAt = UtcAt(checkedOutOn, new TimeOnly(12, 0)),
                UserId = demo.Cleaner.Id,
            });
        }

        private static Payment Payment(DemoContext demo, decimal amount, PaymentKind kind, DateOnly paidOn) => new()
        {
            Amount = amount,
            Kind = kind,
            PaidOn = paidOn,
            UserId = demo.Receptionist.Id,
            CreatedAt = UtcAt(paidOn, new TimeOnly(10, 0)),
        };

        private static DateTime UtcAt(DateOnly date, TimeOnly time)
            => DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Utc);

        // Guests who stay today and the next days have reserved, and one block a day is full (US-22, US-25).
        private async Task SeedSwimmingAsync(DemoContext demo, List<Booking> bookings)
        {
            List<SwimReservation> reservations = [];

            for (int offset = 0; offset < SwimDays; offset++)
            {
                DateOnly date = demo.Today.AddDays(offset);
                List<SwimSlot> slots = await GetOrCreateSlotsAsync(demo, date);
                Dictionary<Guid, int> reserved = await SwimReservationRepository.GetReservedPlacesBySlotAsync(slots.Select(slot => slot.Id).ToList());
                List<Booking> staying = bookings
                    .Where(booking => booking.DeletedAt is null && booking.Status != BookingState.CheckedOut)
                    .Where(booking => booking.ArrivalDate <= date && booking.DepartureDate > date)
                    .ToList();

                reservations.AddRange(PlanSwimming(demo, slots, reserved, staying));
            }

            await SwimReservationRepository.AddRangeAsync(reservations);
        }

        private async Task<List<SwimSlot>> GetOrCreateSlotsAsync(DemoContext demo, DateOnly date)
        {
            List<SwimSlot> slots = await SwimSlotRepository.GetByDateAsync(date);
            if (slots.Count > 0)
                return slots;

            await SwimSlotRepository.TryAddRangeAsync(demo.PoolRules.CreateSwimSlots(date));
            return await SwimSlotRepository.GetByDateAsync(date);
        }

        // One block a day fills up completely (see FullSlotStart); after that some
        // other guests reserve a random block. Nobody reserves more places a day than guests on the booking.
        private static List<SwimReservation> PlanSwimming(DemoContext demo, List<SwimSlot> slots, Dictionary<Guid, int> reserved, List<Booking> staying)
        {
            List<SwimSlot> notStarted = slots
                .Where(slot => !slot.HasStarted(demo.ParkNow))
                .OrderBy(slot => slot.StartTime)
                .ToList();
            SwimSlot? fullSlot = notStarted.FirstOrDefault(slot => slot.StartTime >= FullSlotStart) ?? notStarted.LastOrDefault();
            if (fullSlot is null)
                return [];

            List<SwimReservation> reservations = [];
            foreach (Booking booking in staying)
            {
                List<SwimSlot> open = slots
                    .Where(slot => slot.IsAvailableTo(booking, demo.ParkNow) && reserved.GetValueOrDefault(slot.Id) < slot.Capacity)
                    .ToList();
                if (open.Count == 0)
                    continue;

                bool fillsUp = open.Contains(fullSlot);
                if (!fillsUp && demo.Random.NextDouble() >= SwimChance)
                    continue;

                SwimSlot slot = fillsUp ? fullSlot : open[demo.Random.Next(open.Count)];
                int places = Math.Min(booking.NumberOfGuests, slot.Capacity - reserved.GetValueOrDefault(slot.Id));
                reserved[slot.Id] = reserved.GetValueOrDefault(slot.Id) + places;
                reservations.Add(new SwimReservation() { BookingId = booking.Id, SwimSlotId = slot.Id, NumberOfPeople = places });
            }

            return reservations;
        }

        private sealed class DemoContext
        {
            public required DateOnly Today { get; init; }
            public required DateTimeOffset ParkNow { get; init; }
            public required Random Random { get; init; }
            public required List<Accommodation> Units { get; init; }
            public required List<Season> Seasons { get; init; }
            public required List<AccommodationTypePrice> Prices { get; init; }
            public required List<TouristTaxRate> TaxRates { get; init; }
            public required List<PetFeeRate> PetFeeRates { get; init; }
            public required ParkSettings Settings { get; init; }
            public required PoolRules PoolRules { get; init; }
            public required List<Booking> ExistingBookings { get; init; }
            public required User Receptionist { get; init; }
            public required User Cleaner { get; init; }
            public Dictionary<Guid, NightPriceCalculator> NightPrices { get; } = [];
            public Dictionary<Guid, DateOnly> BookedOn { get; } = [];

            private int GuestNumber;

            public int NextGuestNumber()
                => ++GuestNumber;
        }
    }
}
