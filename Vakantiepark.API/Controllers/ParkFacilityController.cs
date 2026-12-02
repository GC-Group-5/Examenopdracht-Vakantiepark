using Vakantiepark.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Park;

namespace Vakantiepark.API.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class ParkFacilityController : ApiControllerBase
    {
        private readonly IParkFacilityService ParkFacilityService;

        public ParkFacilityController(IParkFacilityService parkFacilityService)
        {
            ParkFacilityService = parkFacilityService;
        }

        // Public: park information holds no personal data (US-20).
        [HttpGet]
        public async Task<IActionResult> GetAllAsync()
            => await RunAsync(() => ParkFacilityService.GetAllAsync());

        // US-59: public, because the storingsnummer is on the park information for everyone. It is a park
        // setting, but ParkSettingsController is for the beheerder only.
        [HttpGet("FaultPhoneNumber")]
        public async Task<IActionResult> GetFaultPhoneNumberAsync()
            => await RunAsync(() => ParkFacilityService.GetFaultPhoneNumberAsync());

        // US-28: staff keep the park information, so guests always see the current times.
        [Authorize(Roles = Roles.Staff)]
        [HttpPost]
        public async Task<IActionResult> CreateAsync(ParkFacilityUpsertRequest request)
            => await RunAsync(() => ParkFacilityService.CreateAsync(request), "Het onderdeel is toegevoegd.");

        [Authorize(Roles = Roles.Staff)]
        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateAsync(Guid id, ParkFacilityUpsertRequest request)
            => await RunAsync(() => ParkFacilityService.UpdateAsync(id, request), "Het onderdeel is gewijzigd.");

        [Authorize(Roles = Roles.Staff)]
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteAsync(Guid id)
            => await RunAsync(() => ParkFacilityService.DeleteAsync(id), "Het onderdeel is verwijderd.");
    }
}
