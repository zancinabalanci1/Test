using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za prijave neustreznih vsebin in uporabnikov (US-38).
    [ApiController]
    [Route("api/prijave")]
    [Produces("application/json")]
    [Authorize]
    public class PrijaveApiController : ControllerBase
    {
        private readonly IPrijaveService _prijave;

        public PrijaveApiController(IPrijaveService prijave)
        {
            _prijave = prijave;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // POST: /api/prijave  { "vrsta": "Ocena", "ocenaId": 3, "razlog": "Zaljivo", "opis": "…" }
        // 201 oddana, 404 mnenje ne obstaja, 400 svoje mnenje, 409 že prijavljeno
        [HttpPost]
        public async Task<ActionResult<PrijavaDto>> Oddaj([FromBody] PrijavaPodatki podatki)
        {
            var rezultat = await _prijave.OddajAsync(UporabnikId, podatki);
            return rezultat.Izid == IzidPrijave.Uspeh
                ? Created($"/api/prijave/{rezultat.Prijava!.Id}", PrijavaDto.Iz(rezultat.Prijava))
                : Napaka(rezultat);
        }

        // GET: /api/prijave/moje
        [HttpGet("moje")]
        public async Task<ActionResult<IReadOnlyList<PrijavaDto>>> Moje()
        {
            return Ok((await _prijave.MojeAsync(UporabnikId)).Select(PrijavaDto.Iz).ToList());
        }

        // GET: /api/prijave?status=Odprta – samo administrator
        [HttpGet]
        [Authorize(Roles = Vloge.Administrator)]
        public async Task<ActionResult<IReadOnlyList<PrijavaDto>>> Seznam([FromQuery] StatusPrijave? status)
        {
            return Ok((await _prijave.SeznamAsync(status)).Select(v => PrijavaDto.Iz(v.Prijava)).ToList());
        }

        // GET: /api/prijave/5 – samo administrator
        [HttpGet("{id:int}")]
        [Authorize(Roles = Vloge.Administrator)]
        public async Task<ActionResult<PrijavaDto>> Podrobnosti(int id)
        {
            var prijava = await _prijave.PridobiAsync(id);
            return prijava is null
                ? Napaka(new RezultatPrijave(IzidPrijave.NiNajdena, PrijaveService.NeobstojecaPrijava))
                : Ok(PrijavaDto.Iz(prijava));
        }

        // PUT: /api/prijave/5/resitev  { "odlocitev": "Odstrani" | "Zavrni", "opomba": "…" } – samo administrator
        [HttpPut("{id:int}/resitev")]
        [Authorize(Roles = Vloge.Administrator)]
        public async Task<ActionResult<PrijavaDto>> Resi(int id, [FromBody] ResitevPodatki podatki)
        {
            var rezultat = await _prijave.ResiAsync(id, podatki, UporabnikId);
            return rezultat.Izid == IzidPrijave.Uspeh ? Ok(PrijavaDto.Iz(rezultat.Prijava!)) : Napaka(rezultat);
        }

        private static ObjectResult Napaka(RezultatPrijave rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidPrijave.NiNajdena => StatusCodes.Status404NotFound,
                IzidPrijave.Podvojena or IzidPrijave.ZeObravnavana => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
