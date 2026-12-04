using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.Application.Extensions
{
    public static class ParkSettingsExtensions
    {
        public static UpdateParkSettingsRequest ToRequest(this ParkSettings settings) => new()
        {
            ArrivalTime = settings.ArrivalTime,
            DepartureTime = settings.DepartureTime,
            CampingArrivalTime = settings.CampingArrivalTime,
            CampingDepartureTime = settings.CampingDepartureTime,
            HighSeasonMinimumNights = settings.HighSeasonMinimumNights,
            HighSeasonMaximumNights = settings.HighSeasonMaximumNights,
            MaximumNights = settings.MaximumNights,
            DepositPercentage = settings.DepositPercentage,
            FreeCancellationDaysBeforeArrival = settings.FreeCancellationDaysBeforeArrival,
            NoRefundDaysBeforeArrival = settings.NoRefundDaysBeforeArrival,
            DepositDueDaysBeforeArrival = settings.DepositDueDaysBeforeArrival,
            PetCleaningFee = settings.PetCleaningFee,
            SecurityDeposit = settings.SecurityDeposit,
            BankAccountNumber = settings.BankAccountNumber,
            BankAccountName = settings.BankAccountName,
            FaultPhoneNumber = settings.FaultPhoneNumber,
            SwimCancellationMinutesBeforeStart = settings.SwimCancellationMinutesBeforeStart,
        };

        // Called after model validation, so every required value is filled in.
        public static void ApplyTo(this UpdateParkSettingsRequest request, ParkSettings settings)
        {
            settings.ArrivalTime = request.ArrivalTime!.Value;
            settings.DepartureTime = request.DepartureTime!.Value;
            settings.CampingArrivalTime = request.CampingArrivalTime!.Value;
            settings.CampingDepartureTime = request.CampingDepartureTime!.Value;
            settings.HighSeasonMinimumNights = request.HighSeasonMinimumNights!.Value;
            settings.HighSeasonMaximumNights = request.HighSeasonMaximumNights!.Value;
            settings.MaximumNights = request.MaximumNights!.Value;
            settings.DepositPercentage = request.DepositPercentage!.Value;
            settings.FreeCancellationDaysBeforeArrival = request.FreeCancellationDaysBeforeArrival!.Value;
            settings.NoRefundDaysBeforeArrival = request.NoRefundDaysBeforeArrival!.Value;
            settings.DepositDueDaysBeforeArrival = request.DepositDueDaysBeforeArrival!.Value;
            settings.PetCleaningFee = request.PetCleaningFee!.Value;
            settings.SecurityDeposit = request.SecurityDeposit!.Value;
            settings.BankAccountNumber = request.BankAccountNumber.Trim();
            settings.BankAccountName = request.BankAccountName.Trim();
            settings.FaultPhoneNumber = request.FaultPhoneNumber.Trim();
            settings.SwimCancellationMinutesBeforeStart = request.SwimCancellationMinutesBeforeStart!.Value;
        }

        public static TimeOnly GetArrivalTime(this ParkSettings settings, AccommodationCategory category)
            => category == AccommodationCategory.CampingPitch ? settings.CampingArrivalTime : settings.ArrivalTime;

        public static TimeOnly GetDepartureTime(this ParkSettings settings, AccommodationCategory category)
            => category == AccommodationCategory.CampingPitch ? settings.CampingDepartureTime : settings.DepartureTime;

        public static AddTouristTaxRateRequest ToRequest(this TouristTaxRate rate) => new()
        {
            AmountPerPersonPerNight = rate.AmountPerPersonPerNight,
            ValidFrom = rate.ValidFrom,
        };

        public static AddPetFeeRateRequest ToRequest(this PetFeeRate rate) => new()
        {
            AmountPerPetPerNight = rate.AmountPerPetPerNight,
            ValidFrom = rate.ValidFrom,
        };

        public static SeasonResponse ToResponse(this Season season) => new()
        {
            Id = season.Id,
            Name = season.Name,
            StartDate = season.StartDate,
            EndDate = season.EndDate,
            IsHighSeason = season.IsHighSeason,
        };

        public static void ApplyTo(this SaveSeasonRequest request, Season season)
        {
            season.Name = request.Name.Trim();
            season.StartDate = request.StartDate!.Value;
            season.EndDate = request.EndDate!.Value;
            season.IsHighSeason = request.IsHighSeason;
        }

        public static TypePricesResponse ToPricesResponse(this AccommodationType type, IEnumerable<Season> seasons, IEnumerable<AccommodationTypePrice> prices) => new()
        {
            Slug = type.Slug,
            Name = type.Name,
            DefaultPricePerNight = type.DefaultPricePerNight,
            CleaningFee = type.CleaningFee,
            SeasonPrices = seasons
                .Select(season => new SeasonPriceRequest
                {
                    SeasonId = season.Id,
                    PricePerNight = prices.FirstOrDefault(price => price.AccommodationTypeId == type.Id && price.SeasonId == season.Id)?.PricePerNight,
                })
                .ToList(),
        };
    }
}
