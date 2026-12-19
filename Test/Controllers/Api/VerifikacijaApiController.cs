using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    public class PotrditevEPosteZahteva
    {
        [Required(ErrorMessage = "Manjka uporabnik.")]
        public string UporabnikId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Manjka potrditveni žeton.")]
        public string Zeton { get; set; } = string.Empty;
    }

    public record RegistracijaApiOdgovor(string Email, string Ime, string Priimek, bool EPostaPotrjena, string Sporocilo);

    public record VerifikacijaOdgovor(string Sporocilo, string? Email);

    // REST API za registracijo in potrditev e-poštnega naslova (US-05).
    [ApiController]
    [Route("api/racun")]
    [Produces("application/json")]
    public class VerifikacijaApiController : ControllerBase
    {
        private readonly IUporabnikiService _uporabniki;
        private readonly IVerifikacijaService _verifikacija;

        public VerifikacijaApiController(IUporabnikiService uporabniki, IVerifikacijaService verifikacija)
        {
            _uporabniki = uporabniki;
            _verifikacija = verifikacija;
        }

        // POST: /api/racun/registracija  { "ime", "priimek", "email", "geslo", "potrditevGesla" }
        [HttpPost("registracija")]
        [AllowAnonymous]
        public async Task<ActionResult<RegistracijaApiOdgovor>> Registracija([FromBody] RegistracijaViewModel podatki)
        {
            var rezultat = await _uporabniki.RegistrirajAsync(podatki);
            if (!rezultat.Rezultat.Succeeded)
            {
                return Napaka(StatusCodes.Status400BadRequest, string.Join(" ", rezultat.Rezultat.Errors.Select(e => e.Description)));
            }

            var uporabnik = rezultat.Uporabnik!;
            var poslano = await _verifikacija.PosljiAsync(uporabnik.Id, VerifikacijaService.Osnova(Request));
            return Created("/api/racun/jaz", new RegistracijaApiOdgovor(
                uporabnik.Email!, uporabnik.Ime, uporabnik.Priimek, false, "Registracija je uspela. " + poslano.Sporocilo));
        }

        // POST: /api/racun/verifikacija  { "uporabnikId", "zeton" } – 200 potrjeno, 409 že uporabljena, 400 neveljavna ali potekla
        [HttpPost("verifikacija")]
        [AllowAnonymous]
        public async Task<ActionResult<VerifikacijaOdgovor>> Potrdi([FromBody] PotrditevEPosteZahteva zahteva)
        {
            var rezultat = await _verifikacija.PotrdiAsync(zahteva.UporabnikId, zahteva.Zeton);
            return rezultat.Izid switch
            {
                IzidVerifikacije.Potrjeno => Ok(new VerifikacijaOdgovor(rezultat.Sporocilo, rezultat.Email)),
                IzidVerifikacije.ZeUporabljena => Napaka(StatusCodes.Status409Conflict, rezultat.Sporocilo),
                _ => Napaka(StatusCodes.Status400BadRequest, rezultat.Sporocilo)
            };
        }

        // POST: /api/racun/verifikacija/ponovno – nova povezava za prijavljenega uporabnika
        [HttpPost("verifikacija/ponovno")]
        [Authorize]
        public async Task<ActionResult<VerifikacijaOdgovor>> PosljiZnova()
        {
            var rezultat = await _verifikacija.PosljiAsync(
                User.FindFirstValue(ClaimTypes.NameIdentifier)!, VerifikacijaService.Osnova(Request));
            return rezultat.Izid switch
            {
                IzidVerifikacije.Poslano => Ok(new VerifikacijaOdgovor(rezultat.Sporocilo, rezultat.Email)),
                IzidVerifikacije.ZePotrjen => Napaka(StatusCodes.Status409Conflict, rezultat.Sporocilo),
                _ => Napaka(StatusCodes.Status404NotFound, rezultat.Sporocilo)
            };
        }

        private static ObjectResult Napaka(int status, string naslov) =>
            new(new ProblemDetails { Status = status, Title = naslov }) { StatusCode = status };
    }
}
