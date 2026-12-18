using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za blokade terminov prostora (US-26).
    [ApiController]
    [Route("api/prostori/{prostorId:int}/blokade")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class BlokadeApiController : ControllerBase
    {
        private readonly IBlokadeTerminovService _blokade;

        public BlokadeApiController(IBlokadeTerminovService blokade)
        {
            _blokade = blokade;
        }

        // GET: /api/prostori/2/blokade
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<BlokadaDto>>> Seznam(int prostorId)
        {
            var rezultat = await _blokade.ZaUpravljalcaAsync(prostorId, Izvajalec.Iz(User));
            return rezultat.Izid == IzidBlokade.Uspeh
                ? Ok(rezultat.Blokade.Select(BlokadaDto.Iz).ToList())
                : Napaka(new RezultatBlokade(rezultat.Izid, BlokadeTerminovService.Sporocilo(rezultat.Izid)));
        }

        // POST: /api/prostori/2/blokade   { "zacetek": "2026-12-24T08:00", "konec": "2026-12-24T12:00", "razlog": "Vzdrževanje" }
        [HttpPost]
        public async Task<ActionResult<BlokadaDto>> Dodaj(int prostorId, [FromBody] BlokadaPodatki podatki)
        {
            var rezultat = await _blokade.DodajAsync(prostorId, podatki, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidBlokade.Uspeh)
            {
                return Napaka(rezultat);
            }

            var dto = BlokadaDto.Iz(rezultat.Blokada!);
            return Created($"/api/prostori/{prostorId}/blokade/{dto.Id}", dto);
        }

        // DELETE: /api/prostori/2/blokade/3
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Odstrani(int prostorId, int id)
        {
            var rezultat = await _blokade.OdstraniAsync(prostorId, id, Izvajalec.Iz(User));
            return rezultat.Izid == IzidBlokade.Uspeh ? NoContent() : Napaka(rezultat);
        }

        // 404 neobstoječ, 403 tuj prostor, 409 prekrivanje, 400 neveljaven čas.
        private static ObjectResult Napaka(RezultatBlokade rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidBlokade.NiNajdena => StatusCodes.Status404NotFound,
                IzidBlokade.Prepovedano => StatusCodes.Status403Forbidden,
                IzidBlokade.Konflikt => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };

            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo })
            {
                StatusCode = status
            };
        }
    }
}
