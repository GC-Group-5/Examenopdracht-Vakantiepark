using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Park;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.API.Controllers
{
    // US-18: rates and park rules are for the beheerder only; a medewerker gets 403.
    [ApiController]
    [Authorize(Roles = Roles.Beheerder)]
    [Route("[controller]")]
    public class ParkSettingsController : ApiControllerBase
    {
        private readonly IParkSettingsService ParkSettingsService;
        private readonly IPoolScheduleService PoolScheduleService;

        public ParkSettingsController(IParkSettingsService parkSettingsService, IPoolScheduleService poolScheduleService)
        {
            ParkSettingsService = parkSettingsService;
            PoolScheduleService = poolScheduleService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAsync()
            => await RunAsync(() => ParkSettingsService.GetAsync());

        [HttpPut]
        public async Task<IActionResult> UpdateAsync(UpdateParkSettingsRequest request)
            => await RunAsync(() => ParkSettingsService.UpdateAsync(request), "De parkregels zijn opgeslagen.");

        [HttpPost("TouristTaxRates")]
        public async Task<IActionResult> AddTouristTaxRateAsync(AddTouristTaxRateRequest request)
            => await RunAsync(() => ParkSettingsService.AddTouristTaxRateAsync(request), "Het nieuwe tarief is toegevoegd.");

        [HttpPost("PetFeeRates")]
        public async Task<IActionResult> AddPetFeeRateAsync(AddPetFeeRateRequest request)
            => await RunAsync(() => ParkSettingsService.AddPetFeeRateAsync(request), "Het nieuwe tarief is toegevoegd.");

        [HttpPost("Seasons")]
        public async Task<IActionResult> CreateSeasonAsync(SaveSeasonRequest request)
            => await RunAsync(() => ParkSettingsService.CreateSeasonAsync(request), "Het seizoen is toegevoegd.");

        [HttpPut("Seasons/{id:guid}")]
        public async Task<IActionResult> UpdateSeasonAsync(Guid id, SaveSeasonRequest request)
            => await RunAsync(() => ParkSettingsService.UpdateSeasonAsync(id, request), "Het seizoen is opgeslagen.");

        [HttpDelete("Seasons/{id:guid}")]
        public async Task<IActionResult> DeleteSeasonAsync(Guid id)
            => await RunAsync(() => ParkSettingsService.DeleteSeasonAsync(id), "Het seizoen is verwijderd.");

        [HttpPut("Prices/{slug}")]
        public async Task<IActionResult> UpdateTypePricesAsync(string slug, UpdateTypePricesRequest request)
            => await RunAsync(() => ParkSettingsService.UpdateTypePricesAsync(slug, request), "De prijzen zijn opgeslagen.");

        // US-58: the pool changes return whether they were saved or first need confirmation, with their own message.
        [HttpGet("Pool")]
        public async Task<IActionResult> GetPoolAsync()
            => await RunAsync(() => PoolScheduleService.GetAsync());

        [HttpPut("Pool")]
        public async Task<IActionResult> UpdatePoolStandardAsync(SavePoolStandardRequest request)
            => await RunAsync(() => PoolScheduleService.UpdateStandardAsync(request));

        [HttpPut("Pool/Weekdays")]
        public async Task<IActionResult> UpdatePoolWeekdaysAsync(SavePoolWeekdaysRequest request)
            => await RunAsync(() => PoolScheduleService.UpdateWeekdaysAsync(request));

        [HttpPost("Pool/Exceptions")]
        public async Task<IActionResult> AddPoolExceptionAsync(SavePoolExceptionRequest request)
            => await RunAsync(() => PoolScheduleService.AddExceptionAsync(request));

        [HttpDelete("Pool/Exceptions/{id:guid}")]
        public async Task<IActionResult> DeletePoolExceptionAsync(Guid id, [FromQuery] bool confirm = false)
            => await RunAsync(() => PoolScheduleService.DeleteExceptionAsync(id, confirm));
    }
}
