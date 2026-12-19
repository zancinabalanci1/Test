using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za delovni čas in cenik prostora (US-22).
    [ApiController]
    [Route("api/prostori/{prostorId:int}")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class UrnikApiController : ControllerBase
    {
        private readonly IUrnikService _urnik;

        public UrnikApiController(IUrnikService urnik)
        {
            _urnik = urnik;
        }

        // GET: /api/prostori/2/urnik – javno
        [HttpGet("urnik")]
        [AllowAnonymous]
        public async Task<ActionResult<UrnikDto>> Urnik(int prostorId)
        {
            var prostor = await _urnik.JavniAsync(prostorId);
            return prostor is null
                ? Napaka(new RezultatUrnika(IzidUrnika.NiNajden, RezultatProstora.Neobstojec.Sporocilo!))
                : Ok(UrnikDto.Iz(prostor));
        }

        // PUT: /api/prostori/2/urnik  { "dnevi": [ { "dan": "Nedelja", "zaprto": true }, { "dan": "Sobota", "od": "09:00", "do": "14:00" } ] }
        [HttpPut("urnik")]
        public async Task<ActionResult<UrnikDto>> ShraniUrnik(int prostorId, [FromBody] UrnikPodatki podatki)
        {
            var rezultat = await _urnik.ShraniUrnikAsync(prostorId, podatki, Izvajalec.Iz(User));
            return rezultat.Izid == IzidUrnika.Uspeh ? Ok(UrnikDto.Iz(rezultat.Prostor!)) : Napaka(rezultat);
        }

        // POST: /api/prostori/2/cenik  { "dnevi": "Vikend", "od": "18:00", "do": "23:00", "cenaNaUro": 100 }
        [HttpPost("cenik")]
        public async Task<ActionResult<CenovnoObdobjeDto>> DodajCeno(int prostorId, [FromBody] CenovnoObdobjePodatki podatki)
        {
            var rezultat = await _urnik.DodajCenoAsync(prostorId, podatki, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidUrnika.Uspeh)
            {
                return Napaka(rezultat);
            }

            var dto = CenovnoObdobjeDto.Iz(rezultat.Cena!);
            return Created($"/api/prostori/{prostorId}/cenik/{dto.Id}", dto);
        }

        // PUT: /api/prostori/2/cenik/3
        [HttpPut("cenik/{cenaId:int}")]
        public async Task<ActionResult<CenovnoObdobjeDto>> PosodobiCeno(int prostorId, int cenaId, [FromBody] CenovnoObdobjePodatki podatki)
        {
            var rezultat = await _urnik.PosodobiCenoAsync(prostorId, cenaId, podatki, Izvajalec.Iz(User));
            return rezultat.Izid == IzidUrnika.Uspeh ? Ok(CenovnoObdobjeDto.Iz(rezultat.Cena!)) : Napaka(rezultat);
        }

        // DELETE: /api/prostori/2/cenik/3
        [HttpDelete("cenik/{cenaId:int}")]
        public async Task<IActionResult> OdstraniCeno(int prostorId, int cenaId)
        {
            var rezultat = await _urnik.OdstraniCenoAsync(prostorId, cenaId, Izvajalec.Iz(User));
            return rezultat.Izid == IzidUrnika.Uspeh ? NoContent() : Napaka(rezultat);
        }

        // 404 neobstoječ, 403 tuj prostor, 409 prekrivanje ali rezervacije izven urnika, 400 neveljavno.
        private static ObjectResult Napaka(RezultatUrnika rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidUrnika.NiNajden => StatusCodes.Status404NotFound,
                IzidUrnika.Prepovedano => StatusCodes.Status403Forbidden,
                IzidUrnika.Konflikt => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
