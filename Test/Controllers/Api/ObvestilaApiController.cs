using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    /// <summary>
    /// REST API za obvestila in opomnike prijavljenega uporabnika (US-16).
    /// </summary>
    [ApiController]
    [Route("api/obvestila")]
    [Produces("application/json")]
    [Authorize]
    public class ObvestilaApiController : ControllerBase
    {
        public const string NeobstojeceObvestilo = "Obvestilo ne obstaja.";

        private readonly IObvestilaService _obvestila;

        public ObvestilaApiController(IObvestilaService obvestila)
        {
            _obvestila = obvestila;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /api/obvestila
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ObvestiloDto>>> Seznam()
        {
            var obvestila = await _obvestila.PridobiAsync(UporabnikId);
            return Ok(obvestila.Select(o => ObvestiloDto.Iz(o)).ToList());
        }

        // GET: /api/obvestila/neprebrana
        [HttpGet("neprebrana")]
        public async Task<ActionResult<SteviloDto>> Neprebrana()
        {
            return Ok(new SteviloDto(await _obvestila.SteviloNeprebranihAsync(UporabnikId)));
        }

        // PUT: /api/obvestila/5/prebrano
        [HttpPut("{id:int}/prebrano")]
        public async Task<IActionResult> Prebrano(int id)
        {
            return await _obvestila.OznaciPrebranoAsync(id, UporabnikId) ? NoContent() : NiNajdeno();
        }

        // PUT: /api/obvestila/prebrana – vsa obvestila označi kot prebrana
        [HttpPut("prebrana")]
        public async Task<ActionResult<SteviloDto>> VsaPrebrana()
        {
            return Ok(new SteviloDto(await _obvestila.OznaciVsaPrebranaAsync(UporabnikId)));
        }

        // DELETE: /api/obvestila/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Izbrisi(int id)
        {
            return await _obvestila.IzbrisiAsync(id, UporabnikId) ? NoContent() : NiNajdeno();
        }

        private static ObjectResult NiNajdeno() =>
            new(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = NeobstojeceObvestilo })
            {
                StatusCode = StatusCodes.Status404NotFound
            };
    }
}
