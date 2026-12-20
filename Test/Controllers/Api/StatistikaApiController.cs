using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za statistiko zasedenosti prostorov (US-40).
    [ApiController]
    [Route("api/statistika")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class StatistikaApiController : ControllerBase
    {
        private readonly IStatistikaService _statistika;

        public StatistikaApiController(IStatistikaService statistika)
        {
            _statistika = statistika;
        }

        // GET: /api/statistika?prostorId=2&od=2026-12-01&do=2026-12-31
        // 200 statistika, 400 neveljavno obdobje, 403 tuj prostor, 404 neobstoječ prostor
        [HttpGet]
        public async Task<ActionResult<Statistika>> Pridobi([FromQuery] StatistikaPodatki podatki)
        {
            var rezultat = await _statistika.PridobiAsync(podatki, Izvajalec.Iz(User));
            if (rezultat.Izid == IzidProstora.Uspeh)
            {
                return Ok(rezultat.Statistika);
            }

            var status = rezultat.Izid == IzidProstora.NiNajden ? StatusCodes.Status404NotFound : StatusCodes.Status403Forbidden;
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
