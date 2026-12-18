using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za poslana e-poštna sporočila prijavljenega uporabnika (US-33).
    [ApiController]
    [Route("api/eposta")]
    [Produces("application/json")]
    [Authorize]
    public class EPostaApiController : ControllerBase
    {
        private readonly IEPostaService _eposta;

        public EPostaApiController(IEPostaService eposta)
        {
            _eposta = eposta;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /api/eposta
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<EPostaDto>>> Seznam()
        {
            var sporocila = await _eposta.SeznamAsync(UporabnikId);
            return Ok(sporocila.Select(EPostaDto.Iz).ToList());
        }

        // GET: /api/eposta/5 – tuje sporočilo vrne 404
        [HttpGet("{id:int}")]
        public async Task<ActionResult<EPostaDto>> Podrobnosti(int id)
        {
            var sporocilo = await _eposta.PridobiAsync(id, UporabnikId);
            if (sporocilo is null)
            {
                return NotFound(new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "E-poštno sporočilo ne obstaja." });
            }

            return Ok(EPostaDto.Iz(sporocilo));
        }
    }
}
