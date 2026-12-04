using Vakantiepark.Shared.Constants;
using Vakantiepark.Application.Validations.Booking;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Settings;
using Microsoft.Extensions.Logging;
using System.Globalization;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Domain.Interfaces.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Extensions;
using Vakantiepark.Shared.DTOs.Booking;
using Vakantiepark.Shared.DTOs.Price;
using Vakantiepark.Shared.DTOs.Reservations;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Filters;
using Vakantiepark.Domain.Constants;

namespace Vakantiepark.Application.Services
{
    public class BookingService : IBookingService
    {
        // A collision is very unlikely with 31^8 possible numbers; this only prevents an endless loop.
        private const int MaxBookingNumberAttempts = 5;

        public const string InvalidLinkMessage = "Deze link is ongeldig.";
        public const string ExpiredLinkMessage = "Deze link is verlopen, omdat je verblijf voorbij is.";
        public const string NotFoundMessage = "We kunnen geen boeking vinden met deze gegevens.";
        public const string CannotChangeMessage = "Deze boeking kun je niet meer zelf wijzigen. Neem contact op met de receptie, dan helpen we je verder.";
        public const string NoUnitForChangeMessage = "Er is in de nieuwe periode geen vrij verblijf van dit type. Je boeking is niet gewijzigd.";
        public const string CannotCancelMessage = "Deze boeking kan niet meer geannuleerd worden. Annuleren kan tot de dag van aankomst.";
        public const string AlreadyCancelledMessage = "Deze boeking is al geannuleerd.";
        public const string ChosenUnitNotFreeMessage = "De gekozen eenheid is in deze periode niet vrij of past niet bij het gezelschap.";
        public const string ReservationNotFoundMessage = "Deze reservering bestaat niet.";
        public const string ReasonRequiredMessage = "Vul een reden voor de annulering in.";
        public const string StayEndedMessage = "Een afgelopen verblijf kan niet meer geannuleerd worden.";
        public const string CheckedInOrOutMessage = "Een ingecheckte of uitgecheckte boeking kan niet meer gewijzigd of geannuleerd worden.";

        private readonly IBookingRepository BookingRepository;
        private readonly IAccommodationUnitRepository AccommodationUnitRepository;
        private readonly IAccommodationTypeRepository AccommodationTypeRepository;
        private readonly IPriceService PriceService;
        private readonly IBookingNumberGenerator BookingNumberGenerator;
        private readonly IRepository<Season> SeasonRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly TimeProvider TimeProvider;
        private readonly IEmailSender EmailSender;
        private readonly FrontendSettings FrontendSettings;
        private readonly ILogger<BookingService> Logger;

        public BookingService(
            IBookingRepository bookingRepository,
            IAccommodationUnitRepository accommodationUnitRepository,
            IAccommodationTypeRepository accommodationTypeRepository,
            IPriceService priceService,
            IBookingNumberGenerator bookingNumberGenerator,
            IRepository<Season> seasonRepository,
            IRepository<ParkSettings> parkSettingsRepository,
            TimeProvider timeProvider,
            IEmailSender emailSender,
            FrontendSettings frontendSettings,
            ILogger<BookingService> logger)
        {
            BookingRepository = bookingRepository;
            AccommodationUnitRepository = accommodationUnitRepository;
            AccommodationTypeRepository = accommodationTypeRepository;
            PriceService = priceService;
            BookingNumberGenerator = bookingNumberGenerator;
            SeasonRepository = seasonRepository;
            ParkSettingsRepository = parkSettingsRepository;
            TimeProvider = timeProvider;
            EmailSender = emailSender;
            FrontendSettings = frontendSettings;
            Logger = logger;
        }

        public async Task<BookingQuoteResponse> GetQuoteAsync(string accommodationTypeSlug, DateOnly arrivalDate, DateOnly departureDate, AccommodationUnitFilter filter, int numberOfChildrenUnder12, string? preferredZone)
        {
            CreateBookingRequestValidation.ValidateStay(accommodationTypeSlug, arrivalDate, departureDate, filter.NumberOfGuests, filter.NumberOfPets, TimeProvider.GetToday());

            AccommodationType type = await GetTypeAsync(accommodationTypeSlug);
            ParkSettings settings = await GetParkSettingsAsync();
            await ValidateStayLengthAsync(arrivalDate, departureDate, settings);
            List<Accommodation> inServiceUnits = await AccommodationUnitRepository.GetInServiceUnitsAsync(type.Slug, arrivalDate, departureDate);
            int maxPets = GetMaximumPets(inServiceUnits);
            CreateBookingRequestValidation.ValidatePetCount(filter.NumberOfPets, maxPets);
            ValidateGuestCount(filter.NumberOfGuests, inServiceUnits);
            List<Accommodation> candidateUnits = await GetCandidateUnitsAsync(type, arrivalDate, departureDate, filter, preferredZone, inServiceUnits);

            PriceSpecificationResponse price = await PriceService.CalculateAsync(type.Slug, arrivalDate, departureDate, filter.NumberOfGuests, numberOfChildrenUnder12, filter.NumberOfPets);

            return new BookingQuoteResponse()
            {
                AccommodationTypeName = type.Name,
                Zone = string.IsNullOrWhiteSpace(preferredZone) ? null : preferredZone.Trim(),
                ArrivalDate = arrivalDate,
                DepartureDate = departureDate,
                ArrivalTime = settings.GetArrivalTime(type.Category),
                DepartureTime = settings.GetDepartureTime(type.Category),
                NumberOfGuests = filter.NumberOfGuests,
                NumberOfChildrenUnder12 = numberOfChildrenUnder12,
                MaxPersons = candidateUnits.Max(unit => unit.MaxPersons),
                MaxPets = maxPets,
                Price = price,
                FreeCancellationDaysBeforeArrival = settings.FreeCancellationDaysBeforeArrival,
                NoRefundDaysBeforeArrival = settings.NoRefundDaysBeforeArrival,
                DepositPercentage = settings.DepositPercentage,
                DepositDueDate = DepositPolicy.DueDate(arrivalDate, settings.FreeCancellationDaysBeforeArrival, settings.DepositDueDaysBeforeArrival, TimeProvider.GetToday()),
                BankAccountNumber = settings.BankAccountNumber,
                BankAccountName = settings.BankAccountName,
            };
        }

        public async Task<BookingResponse> CreateAsync(CreateBookingRequest request, Guid? staffUserId = null)
        {
            request.Validate(TimeProvider.GetToday());

            AccommodationType type = await GetTypeAsync(request.AccommodationTypeSlug);
            ParkSettings settings = await GetParkSettingsAsync();
            await ValidateStayLengthAsync(request.ArrivalDate, request.DepartureDate, settings);
            List<Accommodation> inServiceUnits = await AccommodationUnitRepository.GetInServiceUnitsAsync(type.Slug, request.ArrivalDate, request.DepartureDate);
            int maxPets = GetMaximumPets(inServiceUnits);
            CreateBookingRequestValidation.ValidatePetCount(request.NumberOfPets, maxPets);
            ValidateGuestCount(request.NumberOfGuests, inServiceUnits);

            AccommodationUnitFilter filter = new AccommodationUnitFilter()
            {
                NumberOfGuests = request.NumberOfGuests,
                NumberOfPets = request.NumberOfPets,
                WheelchairAccessible = request.WheelchairAccessible,
            };
            List<Accommodation> candidates = await GetCandidateUnitsAsync(type, request.ArrivalDate, request.DepartureDate, filter, request.PreferredZone, inServiceUnits);

            // The server always calculates the price itself; a price from the browser is never used.
            int childrenUnder12 = request.CoTravellers.CountChildrenUnder12(request.ArrivalDate);
            PriceSpecificationResponse price = await PriceService.CalculateAsync(type.Slug, request.ArrivalDate, request.DepartureDate, request.NumberOfGuests, childrenUnder12, request.NumberOfPets);
            string bookingNumber = await GenerateUniqueBookingNumberAsync();

            // Another guest may book the same unit between the availability check and saving.
            // The database then refuses this booking, and the next free unit is tried.
            foreach (Accommodation unit in candidates)
            {
                Booking booking = request.ToEntity(unit.Id, bookingNumber, price, settings, type.Category, TimeProvider.GetToday());
                booking.CreatedByUserId = staffUserId;

                if (await BookingRepository.TryAddAsync(booking))
                {
                    await SendConfirmationAsync(booking, type, settings);
                    return booking.ToResponse();
                }
            }

            throw new ArgumentException(CreateBookingRequestValidation.NotAvailableMessage);
        }

        // The link from the confirmation email works up to and including the departure date.
        public async Task<MyBookingResponse> GetMineByTokenAsync(string token)
        {
            Booking? booking = await BookingRepository.GetByAccessTokenAsync(token);

            if (booking is null)
                throw new ArgumentException(InvalidLinkMessage);

            if (booking.DepartureDate < TimeProvider.GetToday())
                throw new ArgumentException(ExpiredLinkMessage);

            return ToMine(booking, await GetParkSettingsAsync());
        }

        // For a guest logged in via /Auth/Guest; the id comes from his token, never from the request.
        public async Task<MyBookingResponse> GetMineAsync(Guid bookingId)
        {
            Booking? booking = await BookingRepository.GetByIdWithDetailsAsync(bookingId);

            if (booking is null)
                throw new KeyNotFoundException(NotFoundMessage);

            return ToMine(booking, await GetParkSettingsAsync());
        }

        public async Task<CancellationQuoteResponse> GetCancellationQuoteAsync(BookingAccessRequest access, Guid? guestBookingId)
        {
            Booking booking = await FindOwnBookingAsync(access.Token, guestBookingId);
            ParkSettings settings = await GetParkSettingsAsync();

            if (!CancellationPolicy.CanCancel(booking, TimeProvider.GetToday()))
                throw new ArgumentException(CannotCancelMessage);

            return CancellationQuote(booking, settings, forStaff: false);
        }

        // The same costs for a guest and staff (US-12, US-14); only the explanation is worded for who reads it.
        private CancellationQuoteResponse CancellationQuote(Booking booking, ParkSettings settings, bool forStaff)
        {
            decimal fee = CancellationPolicy.CalculateFee(booking, settings, TimeProvider.GetToday());

            return new CancellationQuoteResponse()
            {
                DaysBeforeArrival = CancellationPolicy.DaysBeforeArrival(booking.ArrivalDate, TimeProvider.GetToday()),
                TotalPrice = booking.TotalPrice,
                CancellationFee = fee,
                Explanation = ExplainFee(booking, settings, fee, forStaff, depositPaid: booking.Status != BookingState.AwaitingDeposit),
            };
        }

        // The fee is calculated again here; an amount from the browser is never used.
        public async Task<MyBookingResponse> CancelAsync(BookingAccessRequest access, Guid? guestBookingId)
        {
            Booking booking = await FindOwnBookingAsync(access.Token, guestBookingId);
            ParkSettings settings = await GetParkSettingsAsync();

            if (!CancellationPolicy.CanCancel(booking, TimeProvider.GetToday()))
                throw new ArgumentException(CannotCancelMessage);

            decimal fee = CancellationPolicy.CalculateFee(booking, settings, TimeProvider.GetToday());
            // Read before cancelling, because cancelling changes the status.
            bool depositPaid = booking.Status != BookingState.AwaitingDeposit;
            await BookingRepository.CancelAsync(booking, fee);
            await SendCancellationAsync(booking, settings, fee, depositPaid, cancelledForLateDeposit: false);

            return ToMine(booking, settings);
        }

        // Checks the change and returns the old and the new price; nothing is saved yet.
        public async Task<ChangeQuoteResponse> GetChangeQuoteAsync(ChangeBookingRequest request, Guid? guestBookingId)
        {
            ChangePlan plan = await PrepareChangeAsync(request, guestBookingId);
            int childrenUnder12 = request.CoTravellers.CountChildrenUnder12(request.ArrivalDate);
            PriceSpecificationResponse newPrice = await PriceService.CalculateAsync(plan.Type.Slug, request.ArrivalDate, request.DepartureDate, request.NumberOfGuests, childrenUnder12, plan.Booking.NumberOfPets);

            return new ChangeQuoteResponse()
            {
                OldTotalPrice = plan.Booking.TotalPrice,
                NewPrice = newPrice,
                OtherUnit = plan.OtherUnit,
            };
        }

        // Every check is done again, so the change is safe even when the quote is old.
        public async Task<MyBookingResponse> ChangeAsync(ChangeBookingRequest request, Guid? guestBookingId)
        {
            ChangePlan plan = await PrepareChangeAsync(request, guestBookingId);
            Booking saved = await ApplyChangeAsync(plan, request);
            return ToMine(saved, plan.Settings);
        }

        // Prices the new stay, saves it and tells the guest; shared by the guest and staff.
        private async Task<Booking> ApplyChangeAsync(ChangePlan plan, ChangeBookingRequest request)
        {
            Booking booking = plan.Booking;
            int childrenUnder12 = request.CoTravellers.CountChildrenUnder12(request.ArrivalDate);
            PriceSpecificationResponse newPrice = await PriceService.CalculateAsync(plan.Type.Slug, request.ArrivalDate, request.DepartureDate, request.NumberOfGuests, childrenUnder12, booking.NumberOfPets);
            decimal oldTotalPrice = booking.TotalPrice;

            booking.ArrivalDate = request.ArrivalDate;
            booking.DepartureDate = request.DepartureDate;
            booking.NumberOfGuests = request.NumberOfGuests;
            booking.NumberOfChildrenUnder12 = childrenUnder12;
            // Only the key: the unit itself was loaded without tracking and must not be saved again.
            booking.AccommodationUnitId = plan.Unit.Id;
            booking.AccommodationPrice = newPrice.AccommodationPrice;
            booking.CleaningFee = newPrice.CleaningFee;
            booking.PetCleaningFee = newPrice.PetCleaningFee;
            booking.PetFee = newPrice.PetFee;
            booking.TouristTax = newPrice.TouristTax;
            booking.TotalPrice = newPrice.TotalPrice;
            booking.Deposit = newPrice.Deposit;

            // An unpaid deposit follows the new arrival; once paid, the due date no longer matters.
            if (booking.Status == BookingState.AwaitingDeposit)
                booking.DepositDueDate = DepositPolicy.DueDate(booking.ArrivalDate, CancellationPolicy.FreeCancellationDays(booking, plan.Settings), plan.Settings.DepositDueDaysBeforeArrival, TimeProvider.GetToday());

            // Someone else may have booked the unit since the check; then nothing is saved.
            if (!await BookingRepository.TryUpdateAsync(booking, request.CoTravellers.ToGuests()))
                throw new ArgumentException(NoUnitForChangeMessage);

            await SendChangeAsync(booking, plan.Type, plan.Unit, oldTotalPrice);

            // Loaded again, so a new unit (and its zone) is on the booking that is returned.
            return await BookingRepository.GetByIdWithDetailsAsync(booking.Id) ?? booking;
        }

        // US-51: every unit of the booking's own type with whether it can take the change, before saving.
        // When none of them can, the other types with at least one unit that can are added as alternatives,
        // only of the same kind: a holiday home is never offered a camping pitch, nor the other way round.
        public async Task<ChangeOptionsResponse> GetChangeOptionsAsync(Guid bookingId, DateOnly arrivalDate, DateOnly departureDate, int numberOfGuests)
        {
            Booking booking = await FindReservationAsync(bookingId);
            AccommodationType currentType = booking.AccommodationUnit.Type;
            CreateBookingRequestValidation.ValidateStay(currentType.Slug, arrivalDate, departureDate, numberOfGuests, booking.NumberOfPets, TimeProvider.GetToday());
            await ValidateStayLengthAsync(arrivalDate, departureDate, await GetParkSettingsAsync());

            List<Accommodation> allUnits = await AccommodationUnitRepository.GetAllWithDetailsAsync();
            ChangeOptionTypeResponse ownType = await ToChangeOptionAsync(booking, currentType, allUnits, arrivalDate, departureDate, numberOfGuests);
            if (ownType.Units.Any(unit => unit.Availability == UnitAvailability.Vrij))
                return new ChangeOptionsResponse() { Types = [ownType] };

            List<ChangeOptionTypeResponse> types = [ownType];
            IEnumerable<AccommodationType> otherTypes = (await AccommodationTypeRepository.GetAllAsync())
                .Where(type => type.Id != currentType.Id && type.Category == currentType.Category)
                .OrderBy(type => type.Name);

            foreach (AccommodationType type in otherTypes)
            {
                ChangeOptionTypeResponse option = await ToChangeOptionAsync(booking, type, allUnits, arrivalDate, departureDate, numberOfGuests);
                if (option.Units.Any(unit => unit.Availability == UnitAvailability.Vrij))
                    types.Add(option);
            }

            return new ChangeOptionsResponse() { CurrentTypeFull = true, Types = types };
        }

        // US-14: the same rules as a guest (availability, price), but without the term. Staff may
        // also edit the main booker and pick the unit; every change is logged with who and when.
        public async Task ChangeByStaffAsync(Guid bookingId, StaffChangeBookingRequest request, Guid staffUserId)
        {
            Booking booking = await FindReservationAsync(bookingId);

            // First the new details, so the age check below uses the new birth date.
            UpdateMainBooker(booking, request);

            ParkSettings settings = await GetParkSettingsAsync();
            AccommodationType type = await GetTypeOfChosenUnitAsync(booking, request.AccommodationUnitCode);
            ChangePlan plan = await PlanChangeAsync(booking, settings, request, type, request.AccommodationUnitCode);

            // No Id: EF then sees a new row; a set Id on a tracked booking makes it try an UPDATE.
            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = $"Gewijzigd: {request.ArrivalDate:dd-MM-yyyy} t/m {request.DepartureDate:dd-MM-yyyy}, {request.NumberOfGuests} personen, eenheid {plan.Unit.Code} ({plan.Type.Name})",
                UserId = staffUserId,
            });

            await ApplyChangeAsync(plan, request);
        }

        public async Task<CancellationQuoteResponse> GetCancellationQuoteForStaffAsync(Guid bookingId)
        {
            Booking booking = await FindCancellableByStaffAsync(bookingId);
            ParkSettings settings = await GetParkSettingsAsync();

            return CancellationQuote(booking, settings, forStaff: true);
        }

        // Unlike a guest, staff may also cancel on or after the arrival day; the fee follows US-12.
        public async Task CancelByStaffAsync(Guid bookingId, StaffCancelBookingRequest request, Guid staffUserId)
        {
            if (string.IsNullOrWhiteSpace(request.Reason))
                throw new ArgumentException(ReasonRequiredMessage);

            Booking booking = await FindCancellableByStaffAsync(bookingId);
            ParkSettings settings = await GetParkSettingsAsync();
            decimal fee = CancellationPolicy.CalculateFee(booking, settings, TimeProvider.GetToday());
            // Read before cancelling, because cancelling changes the status.
            bool depositPaid = booking.Status != BookingState.AwaitingDeposit;
            bool cancelledForLateDeposit = DepositPolicy.IsLate(booking, TimeProvider.GetToday());

            // No Id: EF then sees a new row; a set Id on a tracked booking makes it try an UPDATE.
            booking.Changes.Add(new BookingChange()
            {
                ChangedAt = DateTime.UtcNow,
                Description = "Geannuleerd",
                Reason = request.Reason.Trim(),
                UserId = staffUserId,
            });

            await BookingRepository.CancelAsync(booking, fee);
            await SendCancellationAsync(booking, settings, fee, depositPaid, cancelledForLateDeposit);
        }

        private static void UpdateMainBooker(Booking booking, StaffChangeBookingRequest request)
        {
            booking.Name = request.Name.Trim();
            booking.Email = request.Email.Trim();
            booking.PhoneNumber = request.PhoneNumber.Trim();

            BookingGuest? mainBooker = booking.Guests.FirstOrDefault(guest => guest.IsMainBooker);
            if (mainBooker is null)
                return;

            mainBooker.Name = booking.Name;
            mainBooker.BirthDate = request.BirthDate;
        }

        // Staff may open any booking, but never change or cancel one that is cancelled, checked in or checked out:
        // after check-in the guest is in the unit, after check-out the deposit and damage are settled (US-49).
        private async Task<Booking> FindReservationAsync(Guid bookingId)
        {
            Booking booking = await BookingRepository.GetByIdWithDetailsAsync(bookingId)
                ?? throw new KeyNotFoundException(ReservationNotFoundMessage);

            if (booking.DeletedAt is not null)
                throw new ArgumentException(AlreadyCancelledMessage);

            if (booking.Status is BookingState.CheckedIn or BookingState.CheckedOut)
                throw new ArgumentException(CheckedInOrOutMessage);

            return booking;
        }

        // Units of a type that are in service, fit the party and are not booked by anyone else in the
        // period; the booking itself does not block its own unit.
        private async Task<List<Accommodation>> GetFreeUnitsAsync(Booking booking, string accommodationTypeSlug, DateOnly arrivalDate, DateOnly departureDate, int numberOfGuests)
        {
            AccommodationUnitFilter filter = PartyFilter(booking, numberOfGuests);
            List<Accommodation> units = (await AccommodationUnitRepository.GetInServiceUnitsAsync(accommodationTypeSlug, arrivalDate, departureDate))
                .Where(filter.Matches)
                .ToList();
            List<Guid> bookedUnitIds = await BookingRepository.GetUnitIdsWithOverlappingBookingAsync(
                units.Select(unit => unit.Id).ToList(), arrivalDate, departureDate, booking.Id);

            return units.Where(unit => !bookedUnitIds.Contains(unit.Id)).ToList();
        }

        // All units of the type with their availability, and the price of the new stay in that type.
        private async Task<ChangeOptionTypeResponse> ToChangeOptionAsync(Booking booking, AccommodationType type, List<Accommodation> allUnits, DateOnly arrivalDate, DateOnly departureDate, int numberOfGuests)
        {
            List<Accommodation> units = allUnits.Where(unit => unit.Type.Id == type.Id).ToList();
            HashSet<Guid> inServiceIds = (await AccommodationUnitRepository.GetInServiceUnitsAsync(type.Slug, arrivalDate, departureDate))
                .Select(unit => unit.Id)
                .ToHashSet();
            HashSet<Guid> bookedIds = (await BookingRepository.GetUnitIdsWithOverlappingBookingAsync(units.Select(unit => unit.Id).ToList(), arrivalDate, departureDate, booking.Id))
                .ToHashSet();
            AccommodationUnitFilter filter = PartyFilter(booking, numberOfGuests);

            int childrenUnder12 = booking.Guests.ToCoTravellers().CountChildrenUnder12(arrivalDate);
            PriceSpecificationResponse price = await PriceService.CalculateAsync(type.Slug, arrivalDate, departureDate, numberOfGuests, childrenUnder12, booking.NumberOfPets);

            return new ChangeOptionTypeResponse()
            {
                TypeSlug = type.Slug,
                TypeName = type.Name,
                TotalPrice = price.TotalPrice,
                Units = units
                    .Select(unit => new ChangeOptionUnitResponse()
                    {
                        Code = unit.Code,
                        Zone = unit.Zone.Name,
                        IsCurrent = unit.Id == booking.AccommodationUnitId,
                        Availability = Availability(unit, inServiceIds, bookedIds, filter),
                    })
                    .ToList(),
            };
        }

        // Maintenance first, then other bookings, then whether the unit fits the party.
        private static string Availability(Accommodation unit, HashSet<Guid> inServiceIds, HashSet<Guid> bookedIds, AccommodationUnitFilter filter)
        {
            if (!inServiceIds.Contains(unit.Id))
                return UnitAvailability.Onderhoud;

            if (bookedIds.Contains(unit.Id))
                return UnitAvailability.Geboekt;

            return filter.Matches(unit) ? UnitAvailability.Vrij : UnitAvailability.PastNiet;
        }

        // The new party size; pets and wheelchair access stay as they were booked.
        private static AccommodationUnitFilter PartyFilter(Booking booking, int numberOfGuests) => new()
        {
            NumberOfGuests = numberOfGuests,
            NumberOfPets = booking.NumberOfPets,
            WheelchairAccessible = booking.WheelchairAccessible,
        };

        // No unit chosen: the booking keeps its type. A chosen unit brings its own type, which may differ (US-51).
        private async Task<AccommodationType> GetTypeOfChosenUnitAsync(Booking booking, string? chosenUnitCode)
        {
            if (string.IsNullOrWhiteSpace(chosenUnitCode))
                return booking.AccommodationUnit.Type;

            Accommodation unit = await AccommodationUnitRepository.GetByCodeWithDetailsAsync(chosenUnitCode.Trim())
                ?? throw new ArgumentException(ChosenUnitNotFreeMessage);

            return unit.Type;
        }

        // Staff may cancel on or after the arrival day, but not once the guest has left.
        private async Task<Booking> FindCancellableByStaffAsync(Guid bookingId)
        {
            Booking booking = await FindReservationAsync(bookingId);

            if (booking.DepartureDate <= TimeProvider.GetToday())
                throw new ArgumentException(StayEndedMessage);

            return booking;
        }

        private sealed record ChangePlan(Booking Booking, ParkSettings Settings, AccommodationType Type, Accommodation Unit, bool OtherUnit);

        // The guest's change (US-12): own booking and in time; the other rules are in PlanChangeAsync.
        private async Task<ChangePlan> PrepareChangeAsync(ChangeBookingRequest request, Guid? guestBookingId)
        {
            Booking booking = await FindOwnBookingAsync(request.Token, guestBookingId);
            ParkSettings settings = await GetParkSettingsAsync();

            if (!CancellationPolicy.CanChange(booking, settings, TimeProvider.GetToday()))
                throw new ArgumentException(CannotChangeMessage);

            return await PlanChangeAsync(booking, settings, request, booking.AccommodationUnit.Type, chosenUnitCode: null);
        }

        // The rules a guest and staff share: valid stay and party, high season, and a free unit of
        // the type (the chosen one, else the current one when it is still free, else another).
        // A guest always keeps his type; staff may pick a unit of another type (US-51).
        private async Task<ChangePlan> PlanChangeAsync(Booking booking, ParkSettings settings, ChangeBookingRequest request, AccommodationType type, string? chosenUnitCode)
        {
            CreateBookingRequestValidation.ValidateStay(type.Slug, request.ArrivalDate, request.DepartureDate, request.NumberOfGuests, booking.NumberOfPets, TimeProvider.GetToday());

            BookingGuest? mainBooker = booking.Guests.FirstOrDefault(guest => guest.IsMainBooker);
            if (mainBooker?.BirthDate is DateOnly mainBirthDate && CreateBookingRequestValidation.AgeOn(mainBirthDate, request.ArrivalDate) < CreateBookingRequestValidation.MinimumMainBookerAge)
                throw new ArgumentException($"De hoofdboeker moet op de aankomstdatum minimaal {CreateBookingRequestValidation.MinimumMainBookerAge} jaar zijn.");

            CreateBookingRequestValidation.ValidateCoTravellers(request.NumberOfGuests, request.CoTravellers, TimeProvider.GetToday());
            await ValidateStayLengthAsync(request.ArrivalDate, request.DepartureDate, settings);

            List<Accommodation> freeUnits = await GetFreeUnitsAsync(booking, type.Slug, request.ArrivalDate, request.DepartureDate, request.NumberOfGuests);

            if (!string.IsNullOrWhiteSpace(chosenUnitCode))
            {
                Accommodation chosenUnit = freeUnits.FirstOrDefault(unit => unit.Code.Equals(chosenUnitCode.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new ArgumentException(ChosenUnitNotFreeMessage);

                return new ChangePlan(booking, settings, type, chosenUnit, OtherUnit: chosenUnit.Id != booking.AccommodationUnitId);
            }

            Accommodation? currentUnit = freeUnits.FirstOrDefault(unit => unit.Id == booking.AccommodationUnitId);
            if (currentUnit is not null)
                return new ChangePlan(booking, settings, type, currentUnit, OtherUnit: false);

            Accommodation otherUnit = freeUnits.FirstOrDefault()
                ?? throw new ArgumentException(NoUnitForChangeMessage);

            return new ChangePlan(booking, settings, type, otherUnit, OtherUnit: true);
        }

        // The same two ways in as "Mijn boeking": the code from the email link, or the booking id
        // from the guest login token (/Auth/Guest). Never an id from the request itself.
        private async Task<Booking> FindOwnBookingAsync(string? token, Guid? guestBookingId)
        {
            Booking booking;
            if (!string.IsNullOrWhiteSpace(token))
                booking = await BookingRepository.GetByAccessTokenAsync(token)
                    ?? throw new ArgumentException(InvalidLinkMessage);
            else if (guestBookingId is Guid bookingId)
                booking = await BookingRepository.GetByIdWithDetailsAsync(bookingId)
                    ?? throw new ArgumentException(NotFoundMessage);
            else
                throw new ArgumentException(NotFoundMessage);

            // Another tab or the reception may have cancelled it since the page was opened.
            if (booking.DeletedAt is not null)
                throw new ArgumentException(AlreadyCancelledMessage);

            return booking;
        }

        private static string ExplainFee(Booking booking, ParkSettings settings, decimal fee, bool forStaff, bool depositPaid)
        {
            CultureInfo dutch = new CultureInfo("nl-NL");
            int freeCancellationDays = CancellationPolicy.FreeCancellationDays(booking, settings);
            int noRefundDays = CancellationPolicy.NoRefundDays(booking, settings);

            // US-46: before the deposit is in, nothing has been paid, so nothing can be refunded either.
            if (!depositPaid)
                return ExplainFeeWithoutPayment(fee, freeCancellationDays, forStaff, dutch);

            if (fee == 0m && forStaff)
                return $"Je annuleert een boeking van meer dan {freeCancellationDays} dagen voor aankomst. De boeker krijgt alles terug, inclusief de aanbetaling.";

            if (fee == 0m)
                return $"Je annuleert meer dan {freeCancellationDays} dagen voor aankomst. Dat is kosteloos: je krijgt alles terug, ook de aanbetaling.";

            if (fee == booking.Deposit && forStaff)
                return $"Je annuleert een boeking tussen de {noRefundDays} en {freeCancellationDays} dagen voor aankomst. De boeker krijgt de rest terug, de aanbetaling ({fee.ToString("C", dutch)}) vervalt.";

            if (fee == booking.Deposit)
                return $"Je annuleert {noRefundDays} tot {freeCancellationDays} dagen voor aankomst. De aanbetaling ({fee.ToString("C", dutch)}) vervalt; de rest krijg je terug.";

            if (forStaff)
                return $"Je annuleert een boeking van minder dan {noRefundDays} dagen voor aankomst. De boeker betaalt het volledige verblijf ({fee.ToString("C", dutch)}); de toeristenbelasting ({booking.TouristTax.ToString("C", dutch)}) wordt terugbetaald.";

            return $"Je annuleert minder dan {noRefundDays} dagen voor aankomst. Je betaalt het volledige verblijf ({fee.ToString("C", dutch)}); de toeristenbelasting ({booking.TouristTax.ToString("C", dutch)}) krijg je terug.";
        }

        // "Mijn boeking" plus what the page may offer (US-12) and the costs of a cancelled booking.
        private MyBookingResponse ToMine(Booking booking, ParkSettings settings)
        {
            MyBookingResponse response = booking.ToMyBookingResponse(BookingStatus.Get(booking, TimeProvider.GetToday()));
            response.CanCancel = CancellationPolicy.CanCancel(booking, TimeProvider.GetToday());
            response.CanChange = CancellationPolicy.CanChange(booking, settings, TimeProvider.GetToday());
            response.LastChangeDate = CancellationPolicy.LastFreeCancellationDate(booking, settings);
            response.CancellationFee = booking.CancellationFee;
            response.BankAccountNumber = settings.BankAccountNumber;
            response.BankAccountName = settings.BankAccountName;
            response.FaultPhoneNumber = settings.FaultPhoneNumber;
            return response;
        }


        // Free units of the type that fit the party (the same filter as the search), in the
        // preferred zone when one is given.
        private async Task<List<Accommodation>> GetCandidateUnitsAsync(AccommodationType type, DateOnly arrivalDate, DateOnly departureDate, AccommodationUnitFilter filter, string? preferredZone, List<Accommodation> inServiceUnits)
        {
            List<Accommodation> units = inServiceUnits
                .Where(filter.Matches)
                .ToList();
            if (units.Count == 0)
                throw new ArgumentException(NoFittingUnitMessage(type.Name, filter));

            List<Guid> bookedUnitIds = await BookingRepository.GetUnitIdsWithOverlappingBookingAsync(
                units.Select(unit => unit.Id).ToList(), arrivalDate, departureDate);
            List<Accommodation> freeUnits = units.Where(unit => !bookedUnitIds.Contains(unit.Id)).ToList();
            if (freeUnits.Count == 0)
                throw new ArgumentException(CreateBookingRequestValidation.NotAvailableMessage);

            if (string.IsNullOrWhiteSpace(preferredZone))
                return freeUnits;

            List<Accommodation> inZone = freeUnits
                .Where(unit => string.Equals(unit.Zone.Name, preferredZone.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (inZone.Count == 0)
                throw new ArgumentException($"In de zone {preferredZone.Trim()} is in deze periode geen {type.Name} meer vrij. Kies een andere zone of boek zonder voorkeur.");

            return inZone;
        }

        private static string NoFittingUnitMessage(string typeName, AccommodationUnitFilter filter)
        {
            string place = filter.WheelchairAccessible ? "rolstoeltoegankelijke plek" : "plek";
            string party = $"{filter.NumberOfGuests} personen";
            if (filter.NumberOfPets > 0)
                party += $" met {filter.NumberOfPets} {(filter.NumberOfPets == 1 ? "huisdier" : "huisdieren")}";

            return $"{typeName} heeft geen {place} voor {party}. Kies een ander verblijf.";
        }

        // The same rule as the search, checked again before a stay is quoted, booked or changed.
        private async Task ValidateStayLengthAsync(DateOnly arrivalDate, DateOnly departureDate, ParkSettings settings)
        {
            string? message = StayLengthRule.GetMessage(await SeasonRepository.GetAllAsync(), settings, arrivalDate, departureDate);
            if (message is not null)
                throw new ArgumentException(message);
        }

        private async Task<AccommodationType> GetTypeAsync(string accommodationTypeSlug)
            => await AccommodationTypeRepository.GetBySlugAsync(accommodationTypeSlug.Trim().ToLowerInvariant())
                ?? throw new ArgumentException("Dit verblijf bestaat niet. Kies een verblijf uit het overzicht.");

        private async Task<ParkSettings> GetParkSettingsAsync()
            => (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

        // Without any unit in service the candidate check already explains there is no place.
        private static void ValidateGuestCount(int numberOfGuests, List<Accommodation> units)
        {
            if (units.Count > 0)
                CreateBookingRequestValidation.ValidateGuestCount(numberOfGuests, units.Max(unit => unit.MaxPersons));
        }

        private static int GetMaximumPets(List<Accommodation> units)
        {
            decimal maximum = units
                .Select(unit => unit.GetNumber(FeatureKeys.MaxPets) ?? 0m)
                .DefaultIfEmpty(0m)
                .Max();

            return (int)maximum;
        }

        // US-09: everything is inside the try, so a mail server that is down is logged
        // but never undoes the booking or hides the booking number from the guest.
        private async Task SendConfirmationAsync(Booking booking, AccommodationType type, ParkSettings settings)
        {
            try
            {
                CultureInfo dutch = new CultureInfo("nl-NL");
                string party = string.Join(", ", booking.Guests
                    .OrderByDescending(guest => guest.IsMainBooker)
                    .Select(guest => guest.Name));

                // Personal link to "Mijn boeking" (US-11): the secret token gives access without logging in.
                string myBookingUrl = $"{FrontendSettings.BaseUrl.TrimEnd('/')}/mijn-boeking/{booking.AccessToken}";

                RenderedEmail email = EmailTemplate.Render(EmailTemplate.BookingConfirmation, new Dictionary<string, string>
                {
                    ["Name"] = booking.Name,
                    ["BookingNumber"] = booking.BookingNumber,
                    ["Email"] = booking.Email,
                    ["AccommodationType"] = type.Name,
                    ["ArrivalDate"] = booking.ArrivalDate.ToString("dddd d MMMM yyyy", dutch),
                    ["ArrivalTime"] = booking.ArrivalTime.ToString("HH:mm", dutch),
                    ["DepartureDate"] = booking.DepartureDate.ToString("dddd d MMMM yyyy", dutch),
                    ["DepartureTime"] = booking.DepartureTime.ToString("HH:mm", dutch),
                    ["NumberOfGuests"] = booking.NumberOfGuests == 1 ? "1 persoon" : $"{booking.NumberOfGuests} personen",
                    ["Party"] = party,
                    ["Pets"] = booking.NumberOfPets switch { 0 => "geen", 1 => "1 huisdier", _ => $"{booking.NumberOfPets} huisdieren" },
                    ["WheelchairAccessible"] = booking.WheelchairAccessible ? "ja" : "nee",
                    ["AccommodationPrice"] = booking.AccommodationPrice.ToString("C", dutch),
                    ["CleaningFee"] = booking.CleaningFee.ToString("C", dutch),
                    ["PetCleaningFee"] = booking.PetCleaningFee.ToString("C", dutch),
                    ["PetFee"] = booking.PetFee.ToString("C", dutch),
                    ["TouristTax"] = booking.TouristTax.ToString("C", dutch),
                    ["TotalPrice"] = booking.TotalPrice.ToString("C", dutch),
                    ["SecurityDeposit"] = booking.SecurityDeposit.ToString("C", dutch),
                    ["Deposit"] = booking.Deposit.ToString("C", dutch),
                    ["DepositPercentage"] = settings.DepositPercentage.ToString("0.##", dutch),
                    ["DepositDueDate"] = booking.DepositDueDate.ToString("dddd d MMMM yyyy", dutch),
                    ["BankAccountNumber"] = settings.BankAccountNumber,
                    ["BankAccountName"] = settings.BankAccountName,
                    ["FreeCancellationDays"] = settings.FreeCancellationDaysBeforeArrival.ToString(dutch),
                    ["NoRefundDays"] = settings.NoRefundDaysBeforeArrival.ToString(dutch),
                    ["MyBookingUrl"] = myBookingUrl
                });

                await EmailSender.SendAsync(booking.Email, $"Bevestiging van je boeking {booking.BookingNumber}", email.HtmlBody, email.TextBody);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Could not send the confirmation email for booking {BookingNumber}.", booking.BookingNumber);
            }
        }

        private static string ExplainFeeWithoutPayment(decimal fee, int freeCancellationDays, bool forStaff, CultureInfo dutch)
        {
            if (fee == 0m && forStaff)
                return "De boeker heeft de aanbetaling nog niet betaald. Annuleren is kosteloos en er hoeft niets terugbetaald te worden.";

            if (fee == 0m)
                return "Je hebt de aanbetaling nog niet betaald. Annuleren is kosteloos: je hoeft niets te betalen en er wordt niets terugbetaald.";

            if (forStaff)
                return $"De boeker heeft nog niets betaald. Omdat er binnen {freeCancellationDays} dagen voor aankomst wordt geannuleerd, zijn de annuleringskosten {fee.ToString("C", dutch)}.";

            return $"Je hebt nog niets betaald. Omdat je binnen {freeCancellationDays} dagen voor aankomst annuleert, zijn de annuleringskosten {fee.ToString("C", dutch)}.";
        }

        // Only in the email: the guest did not cancel himself, the park did because the deposit never came in.
        private static string ExplainLateDepositCancellation(decimal fee, CultureInfo dutch)
            => "We hebben je boeking geannuleerd omdat de aanbetaling niet op tijd binnen was."
                + (fee == 0m ? " Je hoeft niets te betalen." : $" De annuleringskosten zijn {fee.ToString("C", dutch)}.");

        // Like the confirmation: a mail server that is down is logged, the cancellation stays.
        private async Task SendCancellationAsync(Booking booking, ParkSettings settings, decimal fee, bool depositPaid, bool cancelledForLateDeposit)
        {
            try
            {
                CultureInfo dutch = new CultureInfo("nl-NL");

                RenderedEmail email = EmailTemplate.Render(EmailTemplate.BookingCancellation, new Dictionary<string, string>
                {
                    ["Name"] = booking.Name,
                    ["BookingNumber"] = booking.BookingNumber,
                    ["AccommodationType"] = booking.AccommodationUnit.Type.Name,
                    ["ArrivalDate"] = booking.ArrivalDate.ToString("dddd d MMMM yyyy", dutch),
                    ["DepartureDate"] = booking.DepartureDate.ToString("dddd d MMMM yyyy", dutch),
                    ["CancellationFee"] = fee.ToString("C", dutch),
                    ["FeeExplanation"] = cancelledForLateDeposit
                        ? ExplainLateDepositCancellation(fee, dutch)
                        : ExplainFee(booking, settings, fee, forStaff: false, depositPaid),
                    ["MyBookingUrl"] = $"{FrontendSettings.BaseUrl.TrimEnd('/')}/mijn-boeking/{booking.AccessToken}"
                });

                await EmailSender.SendAsync(booking.Email, $"Annulering van je boeking {booking.BookingNumber}", email.HtmlBody, email.TextBody);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Could not send the cancellation email for booking {BookingNumber}.", booking.BookingNumber);
            }
        }

        // US-55: the unit is in the email, so a guest moved to another unit (maintenance) knows where he stays.
        private async Task SendChangeAsync(Booking booking, AccommodationType type, Accommodation unit, decimal oldTotalPrice)
        {
            try
            {
                CultureInfo dutch = new CultureInfo("nl-NL");
                string party = string.Join(", ", booking.Guests
                    .OrderByDescending(guest => guest.IsMainBooker)
                    .Select(guest => guest.Name));

                RenderedEmail email = EmailTemplate.Render(EmailTemplate.BookingChange, new Dictionary<string, string>
                {
                    ["Name"] = booking.Name,
                    ["BookingNumber"] = booking.BookingNumber,
                    ["AccommodationType"] = type.Name,
                    ["Accommodation"] = unit.Zone is null ? $"{unit.Name} ({unit.Code})" : $"{unit.Name} ({unit.Code}), zone {unit.Zone.Name}",
                    ["ArrivalDate"] = booking.ArrivalDate.ToString("dddd d MMMM yyyy", dutch),
                    ["ArrivalTime"] = booking.ArrivalTime.ToString("HH:mm", dutch),
                    ["DepartureDate"] = booking.DepartureDate.ToString("dddd d MMMM yyyy", dutch),
                    ["DepartureTime"] = booking.DepartureTime.ToString("HH:mm", dutch),
                    ["NumberOfGuests"] = booking.NumberOfGuests == 1 ? "1 persoon" : $"{booking.NumberOfGuests} personen",
                    ["Party"] = party,
                    ["OldTotalPrice"] = oldTotalPrice.ToString("C", dutch),
                    ["NewTotalPrice"] = booking.TotalPrice.ToString("C", dutch),
                    ["PetFee"] = booking.PetFee.ToString("C", dutch),
                    ["SecurityDeposit"] = booking.SecurityDeposit.ToString("C", dutch),
                    ["Deposit"] = booking.Deposit.ToString("C", dutch),
                    ["MyBookingUrl"] = $"{FrontendSettings.BaseUrl.TrimEnd('/')}/mijn-boeking/{booking.AccessToken}"
                });

                await EmailSender.SendAsync(booking.Email, $"Wijziging van je boeking {booking.BookingNumber}", email.HtmlBody, email.TextBody);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "Could not send the change email for booking {BookingNumber}.", booking.BookingNumber);
            }
        }


        private async Task<string> GenerateUniqueBookingNumberAsync()
        {
            for (int attempt = 0; attempt < MaxBookingNumberAttempts; attempt++)
            {
                string bookingNumber = BookingNumberGenerator.Generate();

                if (!await BookingRepository.ExistsByBookingNumberIncludingDeletedAsync(bookingNumber))
                    return bookingNumber;
            }

            throw new InvalidOperationException("Could not generate a unique booking number.");
        }
    }
}
