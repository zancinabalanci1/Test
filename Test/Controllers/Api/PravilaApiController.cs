using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za pravila uporabe prostora (US-36).
    [ApiController]
    [Route("api/prostori/{prostorId:int}/pravila")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class PravilaApiController : ControllerBase
    {
        private readonly IPravilaService _pravila;

        public PravilaApiController(IPravilaService pravila)
        {
            _pravila = pravila;
        }

        // GET: /api/prostori/2/pravila – javno
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<PravilaDto>> Pravila(int prostorId)
        {
            var prostor = await _pravila.JavnaAsync(prostorId);
            return prostor is null
                ? Napaka(new RezultatPravil(IzidPravil.NiNajden, RezultatProstora.Neobstojec.Sporocilo!))
                : Ok(PravilaDto.Iz(prostor));
        }

        // PUT: /api/prostori/2/pravila  { "pravilaUporabe": "…", "pomembneInformacije": "…" }
        [HttpPut]
        public async Task<ActionResult<PravilaDto>> Shrani(int prostorId, [FromBody] PravilaPodatki podatki)
        {
            var rezultat = await _pravila.ShraniAsync(prostorId, podatki, Izvajalec.Iz(User));
            return rezultat.Izid == IzidPravil.Uspeh ? Ok(PravilaDto.Iz(rezultat.Prostor!)) : Napaka(rezultat);
        }

        // 404 neobstoječ, 403 tuj prostor.
        private static ObjectResult Napaka(RezultatPravil rezultat)
        {
            var status = rezultat.Izid == IzidPravil.NiNajden ? StatusCodes.Status404NotFound : StatusCodes.Status403Forbidden;
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
