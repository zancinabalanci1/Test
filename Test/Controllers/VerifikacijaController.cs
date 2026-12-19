using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.Controllers
{
    // Potrditev e-poštnega naslova prek povezave iz sporočila (US-05).
    public class VerifikacijaController : Controller
    {
        private readonly IVerifikacijaService _verifikacija;

        public VerifikacijaController(IVerifikacijaService verifikacija)
        {
            _verifikacija = verifikacija;
        }

        // GET: /Verifikacija/Potrdi?uporabnik=…&zeton=…
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Potrdi(string? uporabnik, string? zeton)
        {
            return View(await _verifikacija.PotrdiAsync(uporabnik, zeton));
        }

        // POST: /Verifikacija/PosljiZnova
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PosljiZnova()
        {
            var rezultat = await _verifikacija.PosljiAsync(
                User.FindFirstValue(ClaimTypes.NameIdentifier)!, VerifikacijaService.Osnova(Request));
            TempData[RacunController.KljucSporocila] = rezultat.Izid == IzidVerifikacije.Poslano
                ? rezultat.Sporocilo + " Odprite jo v nabiralniku »E-pošta«."
                : rezultat.Sporocilo;
            return RedirectToAction(nameof(RacunController.Profil), "Racun");
        }
    }
}
