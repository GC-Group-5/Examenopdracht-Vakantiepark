using Vakantiepark.Application.Extensions;
using Vakantiepark.Application.Helpers;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Application.Validations.Zones;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Accommodation;

namespace Vakantiepark.Application.Services
{
    // US-31: zones are the location on the park. A change counts at once: the search reads the zones on every request.
    public class ZoneService : IZoneService
    {
        private const string NotFoundMessage = "Deze zone is niet gevonden.";
        private const string DuplicateNameMessage = "Er is al een zone met deze naam in deze categorie.";

        private readonly IZoneRepository ZoneRepository;
        private readonly IAccommodationUnitRepository AccommodationUnitRepository;

        public ZoneService(IZoneRepository zoneRepository, IAccommodationUnitRepository accommodationUnitRepository)
        {
            ZoneRepository = zoneRepository;
            AccommodationUnitRepository = accommodationUnitRepository;
        }

        public async Task<List<ZoneResponse>> GetAllAsync()
        {
            List<Zone> zones = (await ZoneRepository.GetAllAsync()).ToList();
            List<Accommodation> accommodations = (await AccommodationUnitRepository.GetAllAsync()).ToList();

            return zones
                .InDisplayOrder()
                .Select(zone => ToResponse(zone, accommodations.Count(accommodation => accommodation.ZoneId == zone.Id)))
                .ToList();
        }

        public async Task<ZoneResponse> CreateAsync(SaveZoneRequest request)
        {
            AccommodationCategory category = request.ValidateCategory();
            string name = request.Name.Trim();

            Zone? existing = await ZoneRepository.GetByNameIncludingDeletedAsync(name, category);
            if (existing is { DeletedAt: null })
                throw new ArgumentException(DuplicateNameMessage);

            // A deleted zone keeps its name in the database, so adding that name again brings the zone back.
            if (existing is not null)
            {
                existing.Name = name;
                existing.DeletedAt = null;
                await ZoneRepository.UpdateAsync(existing);
                return ToResponse(existing, 0);
            }

            Zone zone = new Zone { Name = name, Category = category };
            await ZoneRepository.AddAsync(zone);
            return ToResponse(zone, 0);
        }

        // Renaming is always allowed; the category only while no accommodation is linked.
        public async Task<ZoneResponse> UpdateAsync(Guid id, SaveZoneRequest request)
        {
            AccommodationCategory category = request.ValidateCategory();
            string name = request.Name.Trim();

            Zone zone = await ZoneRepository.GetByIdAsync(id)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            Zone? sameName = await ZoneRepository.GetByNameIncludingDeletedAsync(name, category);
            if (sameName is not null && sameName.Id != zone.Id)
                throw new ArgumentException(DuplicateNameMessage);

            int numberOfAccommodations = await CountAccommodationsAsync(zone.Id);
            if (category != zone.Category && numberOfAccommodations > 0)
                throw new ArgumentException("Deze zone heeft accommodaties, daarom kan de categorie niet veranderen.");

            zone.Name = name;
            zone.Category = category;
            await ZoneRepository.UpdateAsync(zone);
            return ToResponse(zone, numberOfAccommodations);
        }

        public async Task DeleteAsync(Guid id)
        {
            Zone zone = await ZoneRepository.GetByIdAsync(id)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            if (await CountAccommodationsAsync(zone.Id) > 0)
                throw new ArgumentException("Deze zone heeft nog accommodaties. Koppel ze eerst aan een andere zone.");

            await ZoneRepository.DeleteAsync(zone);
        }

        // A house can't move to a camping zone and the other way round.
        public async Task LinkAccommodationAsync(Guid zoneId, string accommodationCode)
        {
            Zone zone = await ZoneRepository.GetByIdAsync(zoneId)
                ?? throw new KeyNotFoundException(NotFoundMessage);

            Accommodation details = await AccommodationUnitRepository.GetByCodeWithDetailsAsync(AccommodationCode.Normalize(accommodationCode))
                ?? throw new KeyNotFoundException(AccommodationCode.NotFoundMessage(accommodationCode));

            if (details.Type.Category != zone.Category)
                throw new ArgumentException("Deze zone hoort bij een andere categorie dan de accommodatie.");

            // The details are read without tracking; the change is saved on the plain unit.
            Accommodation accommodation = await AccommodationUnitRepository.GetByIdAsync(details.Id)
                ?? throw new KeyNotFoundException(AccommodationCode.NotFoundMessage(accommodationCode));

            accommodation.ZoneId = zone.Id;
            await AccommodationUnitRepository.UpdateAsync(accommodation);
        }

        private async Task<int> CountAccommodationsAsync(Guid zoneId)
            => (await AccommodationUnitRepository.GetAllAsync()).Count(accommodation => accommodation.ZoneId == zoneId);

        private static ZoneResponse ToResponse(Zone zone, int numberOfAccommodations)
        {
            ZoneResponse response = zone.ToResponse<ZoneResponse>();
            response.NumberOfAccommodations = numberOfAccommodations;
            return response;
        }
    }
}
