using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.API.Controllers
{
    [ApiController]
    [Route("[controller]")]
    [Authorize(Roles = Roles.Staff)]
    public class SwimManagementController : ApiControllerBase
    {
        private readonly ISwimSlotService SwimSlotService;

        public SwimManagementController(ISwimSlotService swimSlotService)
        {
            SwimSlotService = swimSlotService;
        }

        [HttpGet]
        public async Task<IActionResult> GetByDateAsync([FromQuery] DateOnly date)
            => await RunAsync(() => SwimSlotService.GetManagementByDateAsync(date));

        [HttpPut("{slotId:guid}/Capacity")]
        [Authorize(Roles = Roles.Beheerder)]
        public async Task<IActionResult> UpdateCapacityAsync(Guid slotId, ChangeSwimSlotCapacityRequest request)
            => await RunAsync(() => SwimSlotService.UpdateCapacityAsync(slotId, request));

        [HttpDelete("{reservationId:guid}/Reservation")]
        [Authorize(Roles = Roles.Beheerder)]
        public async Task<IActionResult> CancelReservationAsync(Guid reservationId)
            => await RunAsync(
                () => SwimSlotService.CancelReservationAsync(reservationId, null),
                "De zwembadreservering is geannuleerd.");
    }
}
