using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za javne športne dogodke in prijave nanje (US-37).
    [ApiController]
    [Route("api/dogodki")]
    [Produces("application/json")]
    [Authorize]
    public class DogodkiApiController : ControllerBase
    {
        private readonly IDogodkiService _dogodki;

        public DogodkiApiController(IDogodkiService dogodki)
        {
            _dogodki = dogodki;
        }

        private Izvajalec Kdo => Izvajalec.Iz(User);

        // GET: /api/dogodki – objavljeni prihajajoči dogodki (javno)
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult<IReadOnlyList<DogodekDto>>> Javni()
        {
            return Ok(await _dogodki.JavniAsync(Kdo.Id));
        }

        // GET: /api/dogodki/moji – dogodki, ki jih organiziram
        [HttpGet("moji")]
        public async Task<ActionResult<IReadOnlyList<DogodekDto>>> Moji()
        {
            return Ok(await _dogodki.MojiAsync(Kdo.Id));
        }

        // GET: /api/dogodki/5 – 200, 404 (ne obstaja ali tuj osnutek)
        [HttpGet("{id:int}")]
        [AllowAnonymous]
        public async Task<ActionResult<DogodekDto>> Podrobnosti(int id)
        {
            var rezultat = await _dogodki.PodrobnostiAsync(id, Kdo);
            return rezultat.Izid == IzidDogodka.Uspeh ? Ok(rezultat.Dogodek) : Napaka(rezultat);
        }

        // POST: /api/dogodki  { "naziv", "opis", "lokacija", "zacetek", "najvecUdelezencev", "objavi" }
        // 201 ustvarjen, 400 neveljavni podatki ali začetek v preteklosti
        [HttpPost]
        public async Task<ActionResult<DogodekDto>> Ustvari([FromBody] DogodekPodatki podatki)
        {
            var rezultat = await _dogodki.UstvariAsync(Kdo.Id, podatki);
            return rezultat.Izid == IzidDogodka.Uspeh ? Created($"/api/dogodki/{rezultat.Dogodek!.Id}", rezultat.Dogodek) : Napaka(rezultat);
        }

        // POST: /api/dogodki/5/objava – 200, 403 tuj dogodek, 404, 409 že objavljen, 400 že minil
        [HttpPost("{id:int}/objava")]
        public async Task<ActionResult<DogodekDto>> Objavi(int id)
        {
            return Odziv(await _dogodki.ObjaviAsync(id, Kdo));
        }

        // POST: /api/dogodki/5/prijava – 200, 400 svoj ali pretekel dogodek, 404, 409 že prijavljen ali zaseden
        [HttpPost("{id:int}/prijava")]
        public async Task<ActionResult<DogodekDto>> Prijavi(int id)
        {
            return Odziv(await _dogodki.PrijaviAsync(id, Kdo.Id));
        }

        // DELETE: /api/dogodki/5/prijava – 200, 404 niste prijavljeni
        [HttpDelete("{id:int}/prijava")]
        public async Task<ActionResult<DogodekDto>> Odjavi(int id)
        {
            return Odziv(await _dogodki.OdjaviAsync(id, Kdo.Id));
        }

        // GET: /api/dogodki/5/udelezenci – samo organizator in administrator; 403, 404
        [HttpGet("{id:int}/udelezenci")]
        public async Task<ActionResult<IReadOnlyList<UdelezenecDto>>> Udelezenci(int id)
        {
            var rezultat = await _dogodki.UdelezenciAsync(id, Kdo);
            return rezultat.Izid == IzidDogodka.Uspeh ? Ok(rezultat.Udelezenci) : Napaka(rezultat);
        }

        private ActionResult<DogodekDto> Odziv(RezultatDogodka rezultat) =>
            rezultat.Izid == IzidDogodka.Uspeh ? Ok(rezultat.Dogodek) : Napaka(rezultat);

        private static ObjectResult Napaka(RezultatDogodka rezultat)
        {
            var status = rezultat.Izid switch
            {
                IzidDogodka.NiNajden => StatusCodes.Status404NotFound,
                IzidDogodka.Prepovedano => StatusCodes.Status403Forbidden,
                IzidDogodka.Konflikt => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
