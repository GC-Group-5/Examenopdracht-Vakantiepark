using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Accommodation;

namespace Vakantiepark.API.Controllers
{
    // US-31: zones are managed by the beheerder only; a medewerker gets 403.
    // The search reads its zone choices from Accommodation/zones, which stays public.
    [ApiController]
    [Authorize(Roles = Roles.Beheerder)]
    [Route("[controller]")]
    public class ZoneController : ApiControllerBase
    {
        private readonly IZoneService ZoneService;

        public ZoneController(IZoneService zoneService)
        {
            ZoneService = zoneService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllAsync()
            => await RunAsync(() => ZoneService.GetAllAsync());

        [HttpPost]
        public async Task<IActionResult> CreateAsync(SaveZoneRequest request)
            => await RunAsync(() => ZoneService.CreateAsync(request), "De zone is toegevoegd.");

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateAsync(Guid id, SaveZoneRequest request)
            => await RunAsync(() => ZoneService.UpdateAsync(id, request), "De zone is gewijzigd.");

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteAsync(Guid id)
            => await RunAsync(() => ZoneService.DeleteAsync(id), "De zone is verwijderd.");

        [HttpPut("{id:guid}/Accommodation/{code}")]
        public async Task<IActionResult> LinkAccommodationAsync(Guid id, string code)
            => await RunAsync(() => ZoneService.LinkAccommodationAsync(id, code), $"Accommodatie {code} is gekoppeld.");
    }
}
