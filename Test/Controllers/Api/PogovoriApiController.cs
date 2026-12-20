using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za neposredno sporočanje z upravljalcem prostora (US-35).
    [ApiController]
    [Route("api/pogovori")]
    [Produces("application/json")]
    [Authorize]
    public class PogovoriApiController : ControllerBase
    {
        private readonly IPogovoriService _pogovori;

        public PogovoriApiController(IPogovoriService pogovori)
        {
            _pogovori = pogovori;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // GET: /api/pogovori – moji pogovori, najnovejši najprej
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<PogovorVrstica>>> Moji()
        {
            return Ok(await _pogovori.MojiAsync(UporabnikId));
        }

        // GET: /api/pogovori/neprebrana
        [HttpGet("neprebrana")]
        public async Task<ActionResult<NeprebranaSporocila>> Neprebrana()
        {
            return Ok(new NeprebranaSporocila(await _pogovori.NeprebranihAsync(UporabnikId)));
        }

        // GET: /api/pogovori/5 – zgodovina pogovora; prejeta sporočila označi kot prebrana
        // 200, 403 nisem udeleženec, 404 ne obstaja
        [HttpGet("{id:int}")]
        public async Task<ActionResult<PogovorPodrobno>> Podrobnosti(int id)
        {
            var rezultat = await _pogovori.OdpriAsync(id, UporabnikId);
            return rezultat.Izid == IzidPogovora.Uspeh ? Ok(rezultat.Pogovor) : Napaka(rezultat);
        }

        // POST: /api/pogovori  { "prostorId": 2, "besedilo": "…" }
        // 201 nov pogovor, 200 sporočilo v obstoječem pogovoru, 400 svoj prostor, 404 prostor ne obstaja
        [HttpPost]
        public async Task<ActionResult<PogovorPodrobno>> Zacni([FromBody] ZacetekPogovora podatki)
        {
            var rezultat = await _pogovori.ZacniAsync(UporabnikId, podatki);
            if (rezultat.Izid != IzidPogovora.Uspeh)
            {
                return Napaka(rezultat);
            }

            return rezultat.Nov ? Created($"/api/pogovori/{rezultat.Pogovor!.Id}", rezultat.Pogovor) : Ok(rezultat.Pogovor);
        }

        // POST: /api/pogovori/5/sporocila  { "besedilo": "…" }
        // 201 poslano, 403 nisem udeleženec, 404 ne obstaja
        [HttpPost("{id:int}/sporocila")]
        public async Task<ActionResult<SporociloPogovoraDto>> Poslji(int id, [FromBody] SporociloPodatki podatki)
        {
            var rezultat = await _pogovori.PosljiAsync(id, UporabnikId, podatki);
            return rezultat.Izid == IzidPogovora.Uspeh ? Created($"/api/pogovori/{id}", rezultat.Novo) : Napaka(rezultat);
        }

        private static ObjectResult Napaka(RezultatPogovora rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidPogovora.NiNajden => StatusCodes.Status404NotFound,
                IzidPogovora.Prepovedano => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
