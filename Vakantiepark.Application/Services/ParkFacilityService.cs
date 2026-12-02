using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Park;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.Application.Services
{
    public class ParkFacilityService : IParkFacilityService
    {
        private const string NotFoundMessage = "Dit onderdeel is niet gevonden.";
        private const string TemplatePhotoUrl = "img/placeholder-image.svg";

        private readonly IParkFacilityRepository ParkFacilityRepository;
        private readonly IRepository<ParkSettings> ParkSettingsRepository;
        private readonly TimeProvider TimeProvider;

        public ParkFacilityService(IParkFacilityRepository parkFacilityRepository, IRepository<ParkSettings> parkSettingsRepository, TimeProvider timeProvider)
        {
            ParkFacilityRepository = parkFacilityRepository;
            ParkSettingsRepository = parkSettingsRepository;
            TimeProvider = timeProvider;
        }

        // Activities that have ended are left out.
        public async Task<List<ParkFacilityResponse>> GetAllAsync()
        {
            DateTimeOffset parkNow = TimeProvider.GetParkNow();
            List<ParkFacility> facilities = await ParkFacilityRepository.GetAllWithOpeningTimesAsync();

            return facilities
                .Where(facility => facility.EndsAt is null || facility.EndsAt > parkNow.UtcDateTime)
                .OrderBy(facility => facility.StartsAt)
                .ThenBy(facility => facility.Name)
                .Select(facility => facility.ToResponse(parkNow))
                .ToList();
        }

        public async Task<string> GetFaultPhoneNumberAsync()
        {
            ParkSettings settings = (await ParkSettingsRepository.GetAllAsync()).FirstOrDefault()
                ?? throw new InvalidOperationException("De parkinstellingen zijn niet ingesteld.");

            return settings.FaultPhoneNumber;
        }

        public async Task<ParkFacilityResponse> CreateAsync(ParkFacilityUpsertRequest request)
        {
            request.Validate();

            ParkFacility facility = new()
            {
                Name = request.Name.Trim(),
                Description = request.Description.Trim(),
                Category = Enum.Parse<ParkFacilityCategory>(request.Category),
                Location = request.Location.Trim(),
                PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? TemplatePhotoUrl : request.PhotoUrl.Trim(),
                ExtraRule = string.IsNullOrWhiteSpace(request.ExtraRule) ? null : request.ExtraRule.Trim(),
                OpeningTimes = BuildOpeningTimes(request),
            };
            await ParkFacilityRepository.AddAsync(facility);

            return facility.ToResponse(TimeProvider.GetParkNow());
        }

        public async Task<ParkFacilityResponse> UpdateAsync(Guid id, ParkFacilityUpsertRequest request)
        {
            request.Validate();

            ParkFacility facility = await ParkFacilityRepository.GetWithOpeningTimesAsync(id)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            facility.Name = request.Name.Trim();
            facility.Description = request.Description.Trim();
            facility.Category = Enum.Parse<ParkFacilityCategory>(request.Category);
            facility.Location = request.Location.Trim();
            facility.PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? TemplatePhotoUrl : request.PhotoUrl.Trim();
            facility.ExtraRule = string.IsNullOrWhiteSpace(request.ExtraRule) ? null : request.ExtraRule.Trim();

            // The week schedule is replaced as a whole: cleared rows are removed, the new ones inserted.
            facility.OpeningTimes.Clear();
            facility.OpeningTimes.AddRange(BuildOpeningTimes(request));
            await ParkFacilityRepository.UpdateAsync(facility);

            return facility.ToResponse(TimeProvider.GetParkNow());
        }

        public async Task DeleteAsync(Guid id)
        {
            ParkFacility facility = await ParkFacilityRepository.GetByIdAsync(id)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            await ParkFacilityRepository.DeleteAsync(facility);
        }

        // Every weekday gets a row; days the staff left out are closed.
        private static List<FacilityOpeningTime> BuildOpeningTimes(ParkFacilityUpsertRequest request)
            => Enum.GetValues<DayOfWeek>()
                .Select(day =>
                {
                    FacilityDayRequest? entry = request.Days.Find(existing => existing.Day == day);
                    return new FacilityOpeningTime { Day = day, OpensAt = entry?.OpensAt, ClosesAt = entry?.ClosesAt };
                })
                .ToList();
    }
}
