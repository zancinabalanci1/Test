using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Upravljanje uporabnikov za administratorja (US-03, US-39, US-42).
    [Authorize(Roles = Vloge.Administrator)]
    public class UporabnikiController : Controller
    {
        public const string KljucNapake = "Napaka";

        private readonly IUpravljanjeUporabnikovService _upravljanje;

        public UporabnikiController(IUpravljanjeUporabnikovService upravljanje)
        {
            _upravljanje = upravljanje;
        }

        // GET: /Uporabniki?iskanje=ana&vloga=Uporabnik&aktiven=false
        [HttpGet]
        public async Task<IActionResult> Index(string? iskanje, string? vloga, bool? aktiven)
        {
            return View(new UporabnikiSeznamViewModel
            {
                Iskanje = iskanje,
                Vloga = vloga,
                Aktiven = aktiven,
                Uporabniki = await _upravljanje.SeznamAsync(iskanje, vloga, aktiven)
            });
        }

        // GET: /Uporabniki/Podrobnosti/{id}
        [HttpGet]
        public async Task<IActionResult> Podrobnosti(string? id)
        {
            var uporabnik = await _upravljanje.PodrobnostiAsync(id);
            if (uporabnik is null)
            {
                return NotFound();
            }

            uporabnik.JeTrenutniUporabnik = uporabnik.Id == TrenutniUporabnikId();
            return View(uporabnik);
        }

        // POST: /Uporabniki/SpremeniVlogo/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SpremeniVlogo(string? id, string vloga)
        {
            return Izid(id, await _upravljanje.SpremeniVlogoAsync(id, vloga, TrenutniUporabnikId()));
        }

        // POST: /Uporabniki/Deaktiviraj/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deaktiviraj(string? id)
        {
            return Izid(id, await _upravljanje.NastaviAktivnostAsync(id, false, TrenutniUporabnikId()));
        }

        // POST: /Uporabniki/Aktiviraj/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Aktiviraj(string? id)
        {
            return Izid(id, await _upravljanje.NastaviAktivnostAsync(id, true, TrenutniUporabnikId()));
        }

        // Sporočilo shranimo v TempData in se vrnemo na podrobnosti uporabnika.
        private IActionResult Izid(string? id, RezultatUpravljanja rezultat)
        {
            if (rezultat.Izid == IzidUpravljanja.NiNajden)
            {
                return NotFound();
            }

            TempData[rezultat.Izid == IzidUpravljanja.Uspeh ? RacunController.KljucSporocila : KljucNapake] =
                rezultat.Sporocilo;
            return RedirectToAction(nameof(Podrobnosti), new { id });
        }

        private string TrenutniUporabnikId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    }
}
