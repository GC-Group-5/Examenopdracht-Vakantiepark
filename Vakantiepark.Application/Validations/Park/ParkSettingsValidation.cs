using Vakantiepark.Domain.Entities;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.Application.Validations.Park
{
    public static class ParkSettingsValidation
    {
        public static void Validate(this UpdateParkSettingsRequest request)
        {
            // Departure before arrival lets one guest leave and the next arrive on the same day.
            if (request.DepartureTime >= request.ArrivalTime)
                throw new ArgumentException("De vertrektijd moet vóór de aankomsttijd liggen.");

            if (request.CampingDepartureTime >= request.CampingArrivalTime)
                throw new ArgumentException("De vertrektijd voor kampeerplaatsen moet vóór de aankomsttijd liggen.");

            if (request.HighSeasonMaximumNights < request.HighSeasonMinimumNights)
                throw new ArgumentException("Het maximum verblijf in het hoogseizoen mag niet kleiner zijn dan het minimum.");

            if (request.NoRefundDaysBeforeArrival > request.FreeCancellationDaysBeforeArrival)
                throw new ArgumentException("Het aantal dagen zonder terugbetaling mag niet groter zijn dan het aantal dagen voor gratis annuleren.");

            // Who books within the free-cancellation term pays at once, so a longer deposit term would never apply.
            if (request.DepositDueDaysBeforeArrival > request.FreeCancellationDaysBeforeArrival)
                throw new ArgumentException("Het aantal dagen voor de aanbetaling mag niet groter zijn dan het aantal dagen voor gratis annuleren.");
        }

        public static void Validate(this AddTouristTaxRateRequest request, IEnumerable<TouristTaxRate> existingRates)
        {
            if (existingRates.Any(rate => rate.ValidFrom == request.ValidFrom))
                throw new ArgumentException("Er is al een tarief met deze ingangsdatum.");
        }

        public static void Validate(this AddPetFeeRateRequest request, IEnumerable<PetFeeRate> existingRates)
        {
            if (existingRates.Any(rate => rate.ValidFrom == request.ValidFrom))
                throw new ArgumentException("Er is al een tarief met deze ingangsdatum.");
        }

        public static void Validate(this UpdateTypePricesRequest request, IEnumerable<AccommodationTypePrice> existingPrices, IEnumerable<Season> seasons)
        {
            if (request.SeasonPrices.Any(seasonPrice => !seasons.Any(season => season.Id == seasonPrice.SeasonId)))
                throw new ArgumentException("Een van de seizoenen bestaat niet meer. Vernieuw de pagina en probeer het opnieuw.");

            // A price row can't be deleted (unique per type and season), so an existing price can only change.
            if (request.SeasonPrices.Any(seasonPrice => seasonPrice.PricePerNight is null && existingPrices.Any(price => price.SeasonId == seasonPrice.SeasonId)))
                throw new ArgumentException("Een seizoensprijs kan niet leeg worden gemaakt. Vul een prijs in.");
        }
    }
}
