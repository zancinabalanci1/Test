using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    /// <summary>
    /// Prijava in odjava za odjemalce REST API-ja (npr. Postman). Po prijavi strežnik
    /// nastavi enak piškotek kot spletna stran, zato veljajo enake vloge in pravice (US-02, US-03).
    /// </summary>
    [ApiController]
    [Route("api/racun")]
    [Produces("application/json")]
    public class RacunApiController : ControllerBase
    {
        private readonly IUporabnikiService _uporabniki;
        private readonly IPrijavaService _prijava;

        public RacunApiController(IUporabnikiService uporabniki, IPrijavaService prijava)
        {
            _uporabniki = uporabniki;
            _prijava = prijava;
        }

        // POST: /api/racun/prijava   { "email": "...", "geslo": "..." }
        [HttpPost("prijava")]
        public async Task<ActionResult<PrijavaApiOdgovor>> Prijava([FromBody] PrijavaApiZahteva zahteva)
        {
            if (await _uporabniki.JeDeaktiviranAsync(zahteva.Email))
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    Napaka(StatusCodes.Status403Forbidden, "Vaš račun je deaktiviran. Obrnite se na administratorja."));
            }

            var rezultat = await _prijava.PrijaviZGeslomAsync(zahteva.Email, zahteva.Geslo, zapomniSi: false);
            if (rezultat.Succeeded)
            {
                return Ok(new PrijavaApiOdgovor("Prijava je uspela.", zahteva.Email));
            }

            return Unauthorized(Napaka(StatusCodes.Status401Unauthorized, rezultat.IsLockedOut
                ? "Zaradi preveč napačnih poskusov je račun začasno zaklenjen."
                : "Napačen e-poštni naslov ali geslo."));
        }

        // POST: /api/racun/odjava
        [HttpPost("odjava")]
        public async Task<IActionResult> Odjava()
        {
            await _prijava.OdjaviAsync();
            return NoContent();
        }

        // GET: /api/racun/jaz
        [HttpGet("jaz")]
        [Authorize]
        public async Task<ActionResult<UporabnikDto>> Jaz()
        {
            var profil = await _uporabniki.PridobiProfilAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty);
            if (profil is null)
            {
                return NotFound(Napaka(StatusCodes.Status404NotFound, "Uporabnik ne obstaja."));
            }

            return Ok(new UporabnikDto(profil.Email, profil.Ime, profil.Priimek, profil.VlogeUporabnika));
        }

        private static ProblemDetails Napaka(int status, string naslov) => new() { Status = status, Title = naslov };
    }
}
