using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za ponavljajoče se rezervacije (US-13).
    [ApiController]
    [Route("api/rezervacije/ponavljajoce")]
    [Produces("application/json")]
    [Authorize]
    public class PonavljajoceApiController : ControllerBase
    {
        private readonly IPonavljajoceService _serije;

        public PonavljajoceApiController(IPonavljajoceService serije)
        {
            _serije = serije;
        }

        // POST: /api/rezervacije/ponavljajoce/preveri  { "prostorId": 2, "dan": "Torek", "ura": 20, "trajanjeUr": 1, "od": "2027-01-05", "do": "2027-03-30" }
        [HttpPost("preveri")]
        public async Task<ActionResult<PredogledSerije>> Preveri([FromBody] SerijaPodatki podatki)
        {
            var rezultat = await _serije.PreveriAsync(podatki);
            return rezultat.Izid == IzidSerije.Uspeh ? Ok(rezultat.Predogled) : Napaka(rezultat);
        }

        // POST: /api/rezervacije/ponavljajoce – rezervira proste termine; 201, 404, 400 neveljavno, 409 noben termin ni prost
        [HttpPost]
        public async Task<ActionResult<SerijaDto>> Ustvari([FromBody] SerijaPodatki podatki)
        {
            var rezultat = await _serije.UstvariAsync(podatki, User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (rezultat.Izid != IzidSerije.Uspeh)
            {
                return Napaka(rezultat);
            }

            var predogled = rezultat.Predogled!;
            return Created($"/api/rezervacije/moje", new SerijaDto(
                rezultat.Serija!, rezultat.Rezervacije!.Select(r => r.Id).ToList(),
                predogled.Termini.Where(t => !t.Prost).ToList(), predogled.SkupnaCena));
        }

        private static ObjectResult Napaka(RezultatSerije rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidSerije.NiNajden => StatusCodes.Status404NotFound,
                IzidSerije.NiProstih => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
