using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za ocene prostorov (US-34).
    [ApiController]
    [Route("api/prostori/{prostorId:int}/ocene")]
    [Produces("application/json")]
    [Authorize]
    public class OceneApiController : ControllerBase
    {
        private readonly IOceneService _ocene;

        public OceneApiController(IOceneService ocene)
        {
            _ocene = ocene;
        }

        private string? UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        // GET: /api/prostori/1/ocene – javno
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<OceneProstoraDto>> Seznam(int prostorId)
        {
            var ocene = await _ocene.ZaProstorAsync(prostorId, UporabnikId);
            return ocene is null ? Napaka(StatusCodes.Status404NotFound, OceneService.NeobstojecProstor) : Ok(ocene.ZaApi());
        }

        // POST: /api/prostori/1/ocene  { "vrednost": 5, "mnenje": "Odlična dvorana." }
        // 201 nova ocena, 200 posodobljena, 400 prostora še ni uporabil, 404 neobstoječ prostor
        [HttpPost]
        public async Task<ActionResult<OcenaPrikaz>> Oddaj(int prostorId, [FromBody] OcenaPodatki podatki)
        {
            var rezultat = await _ocene.OddajAsync(prostorId, UporabnikId!, podatki);
            return rezultat.Izid switch
            {
                IzidOcene.Oddana => Created($"/api/prostori/{prostorId}/ocene/moja", Prikaz(rezultat)),
                IzidOcene.Posodobljena => Ok(Prikaz(rezultat)),
                IzidOcene.NiNajden => Napaka(StatusCodes.Status404NotFound, rezultat.Sporocilo),
                _ => Napaka(StatusCodes.Status400BadRequest, rezultat.Sporocilo)
            };
        }

        // DELETE: /api/prostori/1/ocene/moja
        [HttpDelete("moja")]
        public async Task<IActionResult> Izbrisi(int prostorId)
        {
            return await _ocene.IzbrisiAsync(prostorId, UporabnikId!)
                ? NoContent()
                : Napaka(StatusCodes.Status404NotFound, "Tega prostora še niste ocenili.");
        }

        private static OcenaPrikaz Prikaz(RezultatOcene r) =>
            new(r.Ocena!.Id, "Vi", r.Ocena.Vrednost, r.Ocena.Mnenje, r.Ocena.Oddano, true);

        private static ObjectResult Napaka(int status, string naslov) =>
            new(new ProblemDetails { Status = status, Title = naslov }) { StatusCode = status };
    }
}
