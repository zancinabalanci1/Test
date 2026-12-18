using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.Controllers
{
    // Priljubljeni prostori prijavljenega uporabnika (US-09).
    [Authorize]
    public class PriljubljeniController : Controller
    {
        private readonly IPriljubljeniService _priljubljeni;

        public PriljubljeniController(IPriljubljeniService priljubljeni)
        {
            _priljubljeni = priljubljeni;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /Priljubljeni
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _priljubljeni.SeznamAsync(UporabnikId));
        }

        // POST: /Priljubljeni/Dodaj/5?returnUrl=/Prostori
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Dodaj(int id, string? returnUrl)
        {
            var rezultat = await _priljubljeni.DodajAsync(UporabnikId, id);
            return rezultat.Izid == IzidPriljubljenega.NiNajden ? NotFound() : Nazaj(rezultat, returnUrl);
        }

        // POST: /Priljubljeni/Odstrani/5?returnUrl=/Priljubljeni
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Odstrani(int id, string? returnUrl)
        {
            var rezultat = await _priljubljeni.OdstraniAsync(UporabnikId, id);
            return rezultat.Izid == IzidPriljubljenega.NiNajden ? NotFound() : Nazaj(rezultat, returnUrl);
        }

        // Vrnemo se le na lokalni naslov, da preusmeritve ni mogoče zlorabiti.
        private IActionResult Nazaj(RezultatPriljubljenega rezultat, string? returnUrl)
        {
            TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Index));
        }
    }
}
