using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vakantiepark.API.Extensions;
using Vakantiepark.Application.Interfaces;
using Vakantiepark.Shared.Constants;
using Vakantiepark.Shared.DTOs;
using Vakantiepark.Shared.DTOs.Swimming;

namespace Vakantiepark.API.Controllers
{
    // US-22: only guests logged in with booking number and email; the booking comes from the token,
    // so a guest only ever sees the days of his own stay.
    [ApiController]
    [Route("[controller]")]
    [Authorize(Roles = Roles.Gast)]
    public class SwimSlotController : ApiControllerBase
    {
        private readonly ISwimSlotService SwimSlotService;

        public SwimSlotController(ISwimSlotService swimSlotService)
        {
            SwimSlotService = swimSlotService;
        }

        [HttpGet("Days")]
        public async Task<IActionResult> GetDaysAsync()
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimNames.BookingId), out Guid bookingId))
                return Unauthorized(ApiResponse<List<DateOnly>>.Fail());

            return await RunAsync(() => SwimSlotService.GetDaysAsync(bookingId));
        }

        [HttpGet]
        public async Task<IActionResult> GetByDateAsync([FromQuery] DateOnly date)
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimNames.BookingId), out Guid bookingId))
                return Unauthorized(ApiResponse<SwimDayResponse>.Fail());

            return await RunAsync(() => SwimSlotService.GetByDateAsync(bookingId, date));
        }

        // US-23: the booking comes from the token, never from the request, so a guest only reserves for his own stay.
        [HttpPost("{id:guid}/Reservations")]
        public async Task<IActionResult> ReserveAsync(Guid id, CreateSwimReservationRequest request)
        {
            if (User.GetBookingId() is not Guid bookingId)
                return Unauthorized(ApiResponse<SwimDayResponse>.Fail());

            return await RunAsync(() => SwimSlotService.ReserveAsync(bookingId, id, request), "Je zwemmoment is gereserveerd.");
        }

        // US-24: the guest's own reservations; the booking always comes from the token.
        [HttpGet("Reservations")]
        public async Task<IActionResult> GetMyReservationsAsync()
        {
            if (User.GetBookingId() is not Guid bookingId)
                return Unauthorized(ApiResponse<MySwimReservationsResponse>.Fail());

            return await RunAsync(() => SwimSlotService.GetMyReservationsAsync(bookingId));
        }

        [HttpPost("Reservations/{id:guid}/Cancel")]
        public async Task<IActionResult> CancelMyReservationAsync(Guid id)
        {
            if (User.GetBookingId() is not Guid bookingId)
                return Unauthorized(ApiResponse<MySwimReservationsResponse>.Fail());

            return await RunAsync(() => SwimSlotService.CancelMyReservationAsync(bookingId, id), "Je zwembadreservering is geannuleerd.");
        }

        [HttpPost("Reservations/{id:guid}/Move")]
        public async Task<IActionResult> MoveMyReservationAsync(Guid id, MoveSwimReservationRequest request)
        {
            if (User.GetBookingId() is not Guid bookingId)
                return Unauthorized(ApiResponse<MySwimReservationsResponse>.Fail());

            return await RunAsync(() => SwimSlotService.MoveMyReservationAsync(bookingId, id, request), "Je zwemmoment is verplaatst.");
        }
    }
}
