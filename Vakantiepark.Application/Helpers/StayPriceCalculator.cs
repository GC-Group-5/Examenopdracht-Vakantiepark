using Vakantiepark.Application.Validations.Booking;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Price;

namespace Vakantiepark.Application.Helpers
{
    // US-07: the price of one stay from rates that are already loaded. PriceService uses it for every
    // quote and booking, and the demo data (US-26) too, so a seeded booking costs what the website charges.
    public static class StayPriceCalculator
    {
        public static void ValidateStay(DateOnly arrivalDate, DateOnly departureDate, int numberOfGuests, int numberOfChildrenUnder12, int numberOfPets)
        {
            if (numberOfGuests < 1)
                throw new ArgumentException("Er moet minimaal één gast zijn.", nameof(numberOfGuests));

            if (numberOfPets < 0)
                throw new ArgumentException("Het aantal huisdieren kan niet negatief zijn.", nameof(numberOfPets));

            CreateBookingRequestValidation.ValidateChildrenUnder12(numberOfGuests, numberOfChildrenUnder12);

            if (departureDate.DayNumber - arrivalDate.DayNumber < 1)
                throw new ArgumentException("De vertrekdatum moet na de aankomstdatum liggen.", nameof(departureDate));
        }

        public static PriceSpecificationResponse Calculate(
            AccommodationType type,
            NightPriceCalculator nightPrices,
            List<TouristTaxRate> taxRates,
            List<PetFeeRate> petFeeRates,
            ParkSettings settings,
            DateOnly arrivalDate,
            DateOnly departureDate,
            int numberOfGuests,
            int numberOfChildrenUnder12,
            int numberOfPets)
        {
            ValidateStay(arrivalDate, departureDate, numberOfGuests, numberOfChildrenUnder12, numberOfPets);

            if (taxRates.Count == 0)
                throw new InvalidOperationException("Er is nog geen toeristenbelastingtarief ingesteld.");

            List<TouristTaxRate> ratesByDate = taxRates
                .OrderBy(rate => rate.ValidFrom)
                .ToList();
            List<PetFeeRate> petRatesByDate = petFeeRates
                .OrderBy(rate => rate.ValidFrom)
                .ToList();
            int personsPayingTax = numberOfGuests - numberOfChildrenUnder12;
            decimal accommodationPrice = 0m;
            decimal touristTax = 0m;
            decimal petFee = 0m;

            // The departure day is excluded: that night is not billed.
            for (DateOnly night = arrivalDate; night < departureDate; night = night.AddDays(1))
            {
                accommodationPrice += nightPrices.PriceOf(night);

                // The valid tax rate of a night is the rate with the newest ValidFrom on or before that night.
                TouristTaxRate taxRate = ratesByDate.LastOrDefault(tax => tax.ValidFrom <= night)
                    ?? throw new InvalidOperationException($"Voor de nacht van {night:dd-MM-yyyy} is nog geen geldig toeristenbelastingtarief ingesteld.");

                touristTax += personsPayingTax * taxRate.AmountPerPersonPerNight;

                // US-69: the same rule per pet; a night before the first rate costs nothing extra.
                PetFeeRate? petRate = petRatesByDate.LastOrDefault(rate => rate.ValidFrom <= night);
                petFee += numberOfPets * (petRate?.AmountPerPetPerNight ?? 0m);
            }

            decimal petCleaningFee = numberOfPets > 0 ? settings.PetCleaningFee : 0m;
            decimal totalPrice = accommodationPrice + type.CleaningFee + petCleaningFee + petFee + touristTax;

            return new PriceSpecificationResponse
            {
                AccommodationPrice = accommodationPrice,
                CleaningFee = type.CleaningFee,
                PetCleaningFee = petCleaningFee,
                PetFee = petFee,
                TouristTax = touristTax,
                TotalPrice = totalPrice,
                // Every stay, camping pitches included (client review of 19 November).
                SecurityDeposit = settings.SecurityDeposit,
                Deposit = Math.Round(totalPrice * settings.DepositPercentage / 100m, 2, MidpointRounding.AwayFromZero),
            };
        }
    }
}
