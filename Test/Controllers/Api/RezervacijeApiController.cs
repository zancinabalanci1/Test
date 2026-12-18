using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za rezervacije (US-10, US-12, US-14, US-24).
    [ApiController]
    [Route("api/rezervacije")]
    [Produces("application/json")]
    [Authorize]
    public class RezervacijeApiController : ControllerBase
    {
        private readonly IRezervacijaService _rezervacije;
        private readonly IUpravljanjeRezervacijService _upravljanje;

        public RezervacijeApiController(IRezervacijaService rezervacije, IUpravljanjeRezervacijService upravljanje)
        {
            _rezervacije = rezervacije;
            _upravljanje = upravljanje;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /api/rezervacije/moje
        [HttpGet("moje")]
        public async Task<ActionResult<MojeRezervacijeDto>> Moje()
        {
            var moje = await _rezervacije.PridobiMojeRezervacijeAsync(UporabnikId);
            return Ok(new MojeRezervacijeDto(
                moje.Prihajajoce.Select(r => RezervacijaDto.Iz(r)).ToList(),
                moje.Zakljucene.Select(r => RezervacijaDto.Iz(r)).ToList()));
        }

        // GET: /api/rezervacije/cena?prostorId=2&zacetek=2026-12-24T10:00:00&trajanjeUr=2
        [HttpGet("cena")]
        [AllowAnonymous]
        public async Task<ActionResult<IzracunCeneDto>> Cena([FromQuery] NovaRezervacijaZahteva zahteva)
        {
            var rezultat = await _rezervacije.IzracunajCenoAsync(zahteva.ProstorId, zahteva.Zacetek!.Value, zahteva.TrajanjeUr);
            if (rezultat.Izracun is not null)
            {
                return Ok(IzracunCeneDto.Iz(rezultat.Prostor!, rezultat.Izracun));
            }

            return Napaka(rezultat.Napaka == RezervacijaService.NeobstojecProstor
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest, rezultat.Napaka!);
        }

        // POST: /api/rezervacije   { "prostorId": 2, "zacetek": "2026-12-24T10:00:00", "trajanjeUr": 2 }
        [HttpPost]
        public async Task<ActionResult<RezervacijaDto>> Ustvari([FromBody] NovaRezervacijaZahteva zahteva)
        {
            var rezultat = await _rezervacije.UstvariAsync(
                zahteva.ProstorId, zahteva.Zacetek!.Value, UporabnikId, zahteva.TrajanjeUr);

            if (rezultat.Uspeh)
            {
                var dto = RezervacijaDto.Iz(rezultat.Rezervacija!);
                return Created($"/api/rezervacije/{dto.Id}", dto);
            }

            var status = rezultat.Napaka switch
            {
                RezervacijaService.NeobstojecProstor => StatusCodes.Status404NotFound,
                RezervacijaService.ZasedenTermin => StatusCodes.Status409Conflict,
                var n when n!.StartsWith(RezervacijaService.ZacetekBlokiranega, StringComparison.Ordinal) =>
                    StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return Napaka(status, rezultat.Napaka!);
        }

        // DELETE: /api/rezervacije/5 – uporabnik prekliče svojo rezervacijo (US-14)
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Preklici(int id)
        {
            var rezultat = await _rezervacije.PrekliciAsync(id, UporabnikId);
            if (rezultat.Uspeh)
            {
                return NoContent();
            }

            return Napaka(rezultat.Napaka == RezervacijaService.NeobstojecaRezervacija
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status409Conflict, rezultat.Napaka!);
        }

        // GET: /api/rezervacije/upravljalec?vse=true
        [HttpGet("upravljalec")]
        [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
        public async Task<ActionResult<IReadOnlyList<RezervacijaZaUpravljalca>>> ZaUpravljalca(bool vse = false)
        {
            return Ok(await _upravljanje.PrihajajoceAsync(Izvajalec.Iz(User), samoCakajoce: !vse));
        }

        // PUT: /api/rezervacije/5/potrditev
        [HttpPut("{id:int}/potrditev")]
        [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
        public async Task<IActionResult> Potrdi(int id)
        {
            return Odgovor(await _upravljanje.PotrdiAsync(id, Izvajalec.Iz(User)));
        }

        // PUT: /api/rezervacije/5/zavrnitev   { "razlog": "..." }
        [HttpPut("{id:int}/zavrnitev")]
        [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
        public async Task<IActionResult> Zavrni(
            int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ZavrnitevZahteva? zahteva)
        {
            return Odgovor(await _upravljanje.ZavrniAsync(id, zahteva?.Razlog, Izvajalec.Iz(User)));
        }

        private IActionResult Odgovor(RezultatOdlocitve rezultat) => rezultat.Izid switch
        {
            IzidOdlocitve.Uspeh => Ok(new SporociloDto(rezultat.Sporocilo)),
            IzidOdlocitve.NiNajdena => Napaka(StatusCodes.Status404NotFound, rezultat.Sporocilo),
            IzidOdlocitve.Prepovedano => Napaka(StatusCodes.Status403Forbidden, rezultat.Sporocilo),
            IzidOdlocitve.Konflikt => Napaka(StatusCodes.Status409Conflict, rezultat.Sporocilo),
            _ => Napaka(StatusCodes.Status400BadRequest, rezultat.Sporocilo)
        };

        private static ObjectResult Napaka(int status, string naslov) =>
            new(new ProblemDetails { Status = status, Title = naslov }) { StatusCode = status };
    }
}
