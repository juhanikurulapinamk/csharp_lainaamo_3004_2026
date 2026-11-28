
using System.Security.Claims;
using API.CustomExceptions;
using API.Dtos;
using API.Interfaces;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ReservationsController(IReservationService _reservationService, IMapper _mapper) : ControllerBase
    {
        // POST api/reservations
        [HttpPost]
        public async Task<ActionResult<ReservationDto>> Reserve(ReserveReq req)
        {
            try
            {
                var reservation = await _reservationService.Reserve(req.ItemId, GetUserId());

                return Ok(_mapper.Map<ReservationDto>(reservation));
            }
            catch (NotFoundException e)
            {
                return NotFound(new { title = "item not found", detail = e.Message });
            }
            catch (BusinessRuleException e)
            {
                return Conflict(new { title = "cannot reserve", detail = e.Message });
            }
        }

        // DELETE api/reservations/5
        [HttpDelete("{id}")]
        public async Task<ActionResult> Cancel(int id)
        {
            var role = User.FindFirst(ClaimTypes.Role)!.Value;

            try
            {
                await _reservationService.Cancel(id, GetUserId(), role);

                return NoContent();
            }
            catch (NotFoundException e)
            {
                return NotFound(new { title = "reservation not found", detail = e.Message });
            }
            catch (ForbiddenException e)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { title = "forbidden", detail = e.Message });
            }
        }

        private int GetUserId()
        {
            return int.Parse(User.FindFirst("sub")!.Value);
        }
    }
}