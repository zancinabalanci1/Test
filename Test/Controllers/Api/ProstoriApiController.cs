using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    /// <summary>
    /// REST API za športne prostore. Branje je javno, dodajanje, urejanje in brisanje
    /// pa samo za upravljalce in administratorje (US-20, US-21).
    /// </summary>
    [ApiController]
    [Route("api/prostori")]
    [Produces("application/json")]
    public class ProstoriApiController : ControllerBase
    {
        private readonly IProstorService _prostori;
        private readonly IUpravljanjeProstorovService _upravljanje;

        public ProstoriApiController(IProstorService prostori, IUpravljanjeProstorovService upravljanje)
        {
            _prostori = prostori;
            _upravljanje = upravljanje;
        }

        // GET: /api/prostori?iskanje=tabor&mesto=Maribor&tip=Telovadnica&maxCena=40&minKapaciteta=10&razvrsti=1
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProstorDto>>> Seznam([FromQuery] IskanjeProstorov pogoji)
        {
            var prostori = await _prostori.IsciAsync(pogoji ?? new IskanjeProstorov());
            return Ok(prostori.Select(ProstorDto.Iz).ToList());
        }

        // GET: /api/prostori/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProstorDto>> Podrobnosti(int id)
        {
            var prostor = await _prostori.PridobiAsync(id);
            if (prostor is null)
            {
                return NotFound(Napaka(StatusCodes.Status404NotFound, RezultatProstora.Neobstojec.Sporocilo!));
            }

            return Ok(ProstorDto.Iz(prostor));
        }

        // POST: /api/prostori
        [HttpPost]
        [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
        public async Task<ActionResult<ProstorDto>> Ustvari([FromBody] ProstorPodatki podatki)
        {
            var prostor = await _upravljanje.UstvariAsync(podatki, Izvajalec.Iz(User));
            return CreatedAtAction(nameof(Podrobnosti), new { id = prostor.Id }, ProstorDto.Iz(prostor));
        }

        // PUT: /api/prostori/5
        [HttpPut("{id:int}")]
        [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
        public async Task<ActionResult<ProstorDto>> Posodobi(int id, [FromBody] ProstorPodatki podatki)
        {
            var rezultat = await _upravljanje.PosodobiAsync(id, podatki, Izvajalec.Iz(User));
            return rezultat.Izid == IzidProstora.Uspeh
                ? Ok(ProstorDto.Iz(rezultat.Prostor!))
                : Neuspeh(rezultat);
        }

        // DELETE: /api/prostori/5
        [HttpDelete("{id:int}")]
        [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
        public async Task<IActionResult> Izbrisi(int id)
        {
            var rezultat = await _upravljanje.IzbrisiAsync(id, Izvajalec.Iz(User));
            return rezultat.Izid == IzidProstora.Uspeh ? NoContent() : Neuspeh(rezultat);
        }

        /// <summary>
        /// 404 za neobstoječ prostor, 403 za tuj prostor, 409 za prostor s prihajajočimi rezervacijami.
        /// </summary>
        private ObjectResult Neuspeh(RezultatProstora rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidProstora.NiNajden => StatusCodes.Status404NotFound,
                IzidProstora.Prepovedano => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status409Conflict
            };

            return new ObjectResult(Napaka(status, rezultat.Sporocilo!)) { StatusCode = status };
        }

        private static ProblemDetails Napaka(int status, string naslov) => new() { Status = status, Title = naslov };
    }
}
