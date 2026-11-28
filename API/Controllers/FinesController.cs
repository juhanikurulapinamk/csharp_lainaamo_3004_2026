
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
    public class FinesController(IFineService _fineService, IMapper _mapper) : ControllerBase
    {
        // GET api/fines/mine
        [HttpGet("mine")]
        public async Task<ActionResult<IEnumerable<FineDto>>> GetMyFines()
        {
            var userId = int.Parse(User.FindFirst("sub")!.Value);

            var fines = await _fineService.GetMyFines(userId);

            return Ok(_mapper.Map<IEnumerable<FineDto>>(fines));
        }

        // POST api/fines/5/pay
        [HttpPost("{id}/pay")]
        // Luokan [Authorize] vaatii kirjautumisen, tämä lisäksi roolin
        [Authorize(Policy = "RequireStaffRole")]
        public async Task<ActionResult<FineDto>> MarkPaid(int id)
        {
            try
            {
                var fine = await _fineService.MarkPaid(id);

                return Ok(_mapper.Map<FineDto>(fine));
            }
            catch (NotFoundException e)
            {
                return NotFound(new { title = "fine not found", detail = e.Message });
            }
            catch (BusinessRuleException e)
            {
                return Conflict(new { title = "cannot pay fine", detail = e.Message });
            }
        }
    }
}