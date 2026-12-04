using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Price;

namespace Vakantiepark.Application.Services
{
    // US-07: ONE price service for zoeken, boeken and beheer, so the guest
    // always sees the same amount. Each night is priced with the rate of the
    // season that night falls in, so a stay across a season boundary gets a
    // mixed price. A night that falls in no season, in a season without a
    // rate for this verblijfstype, or when no seasons are configured at all,
    // falls back to the type's default night price. Eindschoonmaak is added
    // once per booking; toeristenbelasting is personen van 12 jaar en ouder × nachten (US-38), and
    // for every night the tax rate that was valid on that night is used (a
    // new rate is a new TouristTaxRate row, so old nights keep the old rate). The pet fee
    // (US-69) works the same way: per pet per night, with the rate of that night.
    // The deposit is the configured percentage of the total.
    public class PriceService : IPriceService
    {
        private readonly IAccommodationTypeRepository TypeRepository;
        private readonly IRepository<Season> SeasonRepository;
        private readonly IRepository<AccommodationTypePrice> PriceRepository;
        private readonly IRepository<TouristTaxRate> TouristTaxRateRepository;
        private readonly IRepository<PetFeeRate> PetFeeRateRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;

        public PriceService(
            IAccommodationTypeRepository typeRepository,
            IRepository<Season> seasonRepository,
            IRepository<AccommodationTypePrice> priceRepository,
            IRepository<TouristTaxRate> touristTaxRateRepository,
            IRepository<PetFeeRate> petFeeRateRepository,
            IRepository<ParkSettings> parkSettingsRepository)
        {
            TypeRepository = typeRepository;
            SeasonRepository = seasonRepository;
            PriceRepository = priceRepository;
            TouristTaxRateRepository = touristTaxRateRepository;
            PetFeeRateRepository = petFeeRateRepository;
            ParkSettingsRepository = parkSettingsRepository;
        }

        public async Task<PriceSpecificationResponse> CalculateAsync(
            string accommodationTypeSlug,
            DateOnly arrivalDate,
            DateOnly departureDate,
            int numberOfGuests,
            int numberOfChildrenUnder12,
            int numberOfPets)
        {
            StayPriceCalculator.ValidateStay(arrivalDate, departureDate, numberOfGuests, numberOfChildrenUnder12, numberOfPets);

            AccommodationType? type = await TypeRepository.GetBySlugAsync(accommodationTypeSlug);
            if (type is null)
                throw new ArgumentException($"Onbekende verblijfstype '{accommodationTypeSlug}'.", nameof(accommodationTypeSlug));

            NightPriceCalculator nightPrices = new NightPriceCalculator(
                type, await SeasonRepository.GetAllAsync(), await PriceRepository.GetAllAsync());
            List<TouristTaxRate> taxRates = (await TouristTaxRateRepository.GetAllAsync()).ToList();
            List<PetFeeRate> petFeeRates = (await PetFeeRateRepository.GetAllAsync()).ToList();
            ParkSettings settings = (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

            return StayPriceCalculator.Calculate(type, nightPrices, taxRates, petFeeRates, settings, arrivalDate, departureDate, numberOfGuests, numberOfChildrenUnder12, numberOfPets);
        }
    }
}
