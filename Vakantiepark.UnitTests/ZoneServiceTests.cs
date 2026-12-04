using Moq;
using Vakantiepark.Application.Services;
using Vakantiepark.Domain.Entities;
using Vakantiepark.Domain.Enums;
using Vakantiepark.Domain.Interfaces.Repositories;
using Vakantiepark.Shared.DTOs.Accommodation;
using Xunit;

namespace Vakantiepark.UnitTests
{
    // US-31: zones per category, and accommodations only in a zone of their own category.
    public class ZoneServiceTests
    {
        private readonly Mock<IZoneRepository> _zoneRepository = new Mock<IZoneRepository>();
        private readonly Mock<IAccommodationUnitRepository> _accommodationUnitRepository = new Mock<IAccommodationUnitRepository>();

        private readonly Zone _waterkantHouses = new Zone { Id = Guid.NewGuid(), Name = "Waterkant", Category = AccommodationCategory.HolidayHome };
        private readonly Zone _waterkantCamping = new Zone { Id = Guid.NewGuid(), Name = "Waterkant", Category = AccommodationCategory.CampingPitch };

        public ZoneServiceTests()
        {
            foreach (Zone zone in new[] { _waterkantHouses, _waterkantCamping })
                _zoneRepository.Setup(repository => repository.GetByIdAsync(zone.Id)).ReturnsAsync(zone);

            _zoneRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync([_waterkantHouses, _waterkantCamping]);
            SetAccommodations();
        }

        private ZoneService CreateService() => new ZoneService(_zoneRepository.Object, _accommodationUnitRepository.Object);

        private void SetAccommodations(params Accommodation[] accommodations)
            => _accommodationUnitRepository.Setup(repository => repository.GetAllAsync()).ReturnsAsync(accommodations.ToList());

        private Accommodation AddHouse(string code, Zone zone)
        {
            Accommodation house = TestData.CreateAccommodation(code, configure: unit =>
            {
                unit.ZoneId = zone.Id;
                unit.Zone = zone;
                unit.Type = TestData.CreateAccommodationType();
            });
            _accommodationUnitRepository.Setup(repository => repository.GetByCodeWithDetailsAsync(code)).ReturnsAsync(house);
            _accommodationUnitRepository.Setup(repository => repository.GetByIdAsync(house.Id)).ReturnsAsync(house);
            return house;
        }

        [Fact]
        public async Task GetAllAsync_CountsTheAccommodationsPerZone()
        {
            SetAccommodations(AddHouse("A1", _waterkantHouses), AddHouse("A2", _waterkantHouses));

            List<ZoneResponse> result = await CreateService().GetAllAsync();

            Assert.Equal(2, result.Single(zone => zone.Id == _waterkantHouses.Id).NumberOfAccommodations);
            Assert.Equal(0, result.Single(zone => zone.Id == _waterkantCamping.Id).NumberOfAccommodations);
        }

        [Fact]
        public async Task CreateAsync_NewName_AddsTheZone()
        {
            ZoneResponse result = await CreateService().CreateAsync(new SaveZoneRequest { Name = " Bosrand ", Category = "CampingPitch" });

            Assert.Equal("Bosrand", result.Name);
            _zoneRepository.Verify(repository => repository.AddAsync(It.Is<Zone>(zone => zone.Name == "Bosrand" && zone.Category == AccommodationCategory.CampingPitch)), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_NameExistsInTheCategory_Throws()
        {
            _zoneRepository.Setup(repository => repository.GetByNameIncludingDeletedAsync("waterkant", AccommodationCategory.HolidayHome)).ReturnsAsync(_waterkantHouses);

            await Assert.ThrowsAsync<ArgumentException>(() => CreateService().CreateAsync(new SaveZoneRequest { Name = "waterkant", Category = "HolidayHome" }));
        }

        [Fact]
        public async Task CreateAsync_NameOfADeletedZone_BringsItBack()
        {
            Zone deleted = new Zone { Id = Guid.NewGuid(), Name = "Parkcentrum", Category = AccommodationCategory.HolidayHome, DeletedAt = DateTime.UtcNow };
            _zoneRepository.Setup(repository => repository.GetByNameIncludingDeletedAsync("Parkcentrum", AccommodationCategory.HolidayHome)).ReturnsAsync(deleted);

            ZoneResponse result = await CreateService().CreateAsync(new SaveZoneRequest { Name = "Parkcentrum", Category = "HolidayHome" });

            Assert.Equal(deleted.Id, result.Id);
            Assert.Null(deleted.DeletedAt);
            _zoneRepository.Verify(repository => repository.AddAsync(It.IsAny<Zone>()), Times.Never);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Bungalow")]
        [InlineData("5")]
        public async Task CreateAsync_UnknownCategory_Throws(string category)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => CreateService().CreateAsync(new SaveZoneRequest { Name = "Bosrand", Category = category }));
        }

        [Fact]
        public async Task UpdateAsync_Rename_SavesTheNewName()
        {
            await CreateService().UpdateAsync(_waterkantHouses.Id, new SaveZoneRequest { Name = "Aan het water", Category = "HolidayHome" });

            Assert.Equal("Aan het water", _waterkantHouses.Name);
            _zoneRepository.Verify(repository => repository.UpdateAsync(_waterkantHouses), Times.Once);
        }

        [Fact]
        public async Task UpdateAsync_OtherCategoryWhileAccommodationsAreLinked_Throws()
        {
            SetAccommodations(AddHouse("A1", _waterkantHouses));

            await Assert.ThrowsAsync<ArgumentException>(() => CreateService().UpdateAsync(_waterkantHouses.Id, new SaveZoneRequest { Name = "Waterkant", Category = "CampingPitch" }));
        }

        [Fact]
        public async Task DeleteAsync_ZoneWithAccommodations_Throws()
        {
            SetAccommodations(AddHouse("A1", _waterkantHouses));

            await Assert.ThrowsAsync<ArgumentException>(() => CreateService().DeleteAsync(_waterkantHouses.Id));
            _zoneRepository.Verify(repository => repository.DeleteAsync(It.IsAny<Zone>()), Times.Never);
        }

        [Fact]
        public async Task DeleteAsync_EmptyZone_Deletes()
        {
            await CreateService().DeleteAsync(_waterkantCamping.Id);

            _zoneRepository.Verify(repository => repository.DeleteAsync(_waterkantCamping), Times.Once);
        }

        [Fact]
        public async Task LinkAccommodationAsync_ZoneOfTheSameCategory_MovesTheAccommodation()
        {
            Zone bosrand = new Zone { Id = Guid.NewGuid(), Name = "Bosrand", Category = AccommodationCategory.HolidayHome };
            _zoneRepository.Setup(repository => repository.GetByIdAsync(bosrand.Id)).ReturnsAsync(bosrand);
            Accommodation house = AddHouse("A1", _waterkantHouses);

            await CreateService().LinkAccommodationAsync(bosrand.Id, "a1");

            Assert.Equal(bosrand.Id, house.ZoneId);
            _accommodationUnitRepository.Verify(repository => repository.UpdateAsync(house), Times.Once);
        }

        [Fact]
        public async Task LinkAccommodationAsync_ZoneOfTheOtherCategory_Throws()
        {
            Accommodation house = AddHouse("A1", _waterkantHouses);

            await Assert.ThrowsAsync<ArgumentException>(() => CreateService().LinkAccommodationAsync(_waterkantCamping.Id, "A1"));
            Assert.Equal(_waterkantHouses.Id, house.ZoneId);
        }
    }
}
