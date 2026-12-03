using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.API.Controllers
{
    // US-25: every staff member sees who comes swimming; only a beheerder changes capacities or cancels.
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
        public async Task<IActionResult> GetByDateAsync([FromQuery, BindRequired] DateOnly date)
            => await RunAsync(() => SwimSlotService.GetManagementByDateAsync(date));

        [HttpPut("{id:guid}/Capacity")]
        [Authorize(Roles = Roles.Beheerder)]
        public async Task<IActionResult> UpdateCapacityAsync(Guid id, ChangeSwimSlotCapacityRequest request)
            => await RunAsync(() => SwimSlotService.UpdateCapacityAsync(id, request), "De capaciteit is gewijzigd.");

        // US-23/US-33: the reception books for a guest who calls; a guest himself uses SwimSlot, with the booking from his token.
        [HttpPost("{id:guid}/Reservations")]
        public async Task<IActionResult> ReserveForBookingNumberAsync(Guid id, CreateStaffSwimReservationRequest request)
            => await RunAsync(() => SwimSlotService.ReserveForBookingNumberAsync(id, request), "Het zwemmoment is gereserveerd voor de gast.");

        [HttpDelete("Reservations/{id:guid}")]
        [Authorize(Roles = Roles.Beheerder)]
        public async Task<IActionResult> CancelReservationAsync(Guid id)
            => await RunAsync(() => SwimSlotService.CancelReservationAsync(id), "De reservering is geannuleerd. De gast krijgt een e-mail.");
    }
}
