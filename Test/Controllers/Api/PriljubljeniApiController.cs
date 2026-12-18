using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za priljubljene prostore prijavljenega uporabnika (US-09).
    [ApiController]
    [Route("api/priljubljeni")]
    [Produces("application/json")]
    [Authorize]
    public class PriljubljeniApiController : ControllerBase
    {
        private readonly IPriljubljeniService _priljubljeni;

        public PriljubljeniApiController(IPriljubljeniService priljubljeni)
        {
            _priljubljeni = priljubljeni;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /api/priljubljeni
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ProstorDto>>> Seznam()
        {
            var prostori = await _priljubljeni.SeznamAsync(UporabnikId);
            return Ok(prostori.Select(ProstorDto.Iz).ToList());
        }

        // POST: /api/priljubljeni/5 – 201 dodan, 409 že priljubljen, 404 neobstoječ prostor
        [HttpPost("{prostorId:int}")]
        public async Task<ActionResult<ProstorDto>> Dodaj(int prostorId)
        {
            var rezultat = await _priljubljeni.DodajAsync(UporabnikId, prostorId);
            return rezultat.Izid switch
            {
                IzidPriljubljenega.Uspeh => Created($"/api/priljubljeni/{prostorId}", ProstorDto.Iz(rezultat.Prostor!)),
                IzidPriljubljenega.ZeObstaja => Napaka(StatusCodes.Status409Conflict, rezultat.Sporocilo),
                _ => Napaka(StatusCodes.Status404NotFound, rezultat.Sporocilo)
            };
        }

        // DELETE: /api/priljubljeni/5
        [HttpDelete("{prostorId:int}")]
        public async Task<IActionResult> Odstrani(int prostorId)
        {
            var rezultat = await _priljubljeni.OdstraniAsync(UporabnikId, prostorId);
            return rezultat.Izid == IzidPriljubljenega.Uspeh
                ? NoContent()
                : Napaka(StatusCodes.Status404NotFound, rezultat.Sporocilo);
        }

        private static ObjectResult Napaka(int status, string naslov) =>
            new(new ProblemDetails { Status = status, Title = naslov }) { StatusCode = status };
    }
}
