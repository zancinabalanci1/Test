using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Upravljalec ureja pravila uporabe svojega prostora (US-36).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class PravilaController : Controller
    {
        private readonly IPravilaService _pravila;

        public PravilaController(IPravilaService pravila)
        {
            _pravila = pravila;
        }

        // GET: /Pravila/Index/5
        [HttpGet]
        public async Task<IActionResult> Index(int id)
        {
            var rezultat = await _pravila.PridobiAsync(id, Izvajalec.Iz(User));
            return rezultat.Izid == IzidPravil.Uspeh
                ? Prikazi(rezultat.Prostor!, PravilaPodatki.Iz(rezultat.Prostor!))
                : Neuspeh(rezultat.Izid);
        }

        // POST: /Pravila/Shrani/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Shrani(int id, [Bind(Prefix = nameof(PravilaViewModel.Pravila))] PravilaPodatki pravila)
        {
            if (!ModelState.IsValid)
            {
                var prostor = await _pravila.PridobiAsync(id, Izvajalec.Iz(User));
                return prostor.Izid == IzidPravil.Uspeh ? Prikazi(prostor.Prostor!, pravila) : Neuspeh(prostor.Izid);
            }

            var rezultat = await _pravila.ShraniAsync(id, pravila, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidPravil.Uspeh)
            {
                return Neuspeh(rezultat.Izid);
            }

            TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
            return RedirectToAction(nameof(Index), new { id });
        }

        private ViewResult Prikazi(SportniProstor prostor, PravilaPodatki pravila) =>
            View(nameof(Index), new PravilaViewModel { Prostor = prostor, Pravila = pravila });

        // Neobstoječ prostor vrne 404, tuj prostor »Dostop zavrnjen«.
        private IActionResult Neuspeh(IzidPravil izid) =>
            izid == IzidPravil.NiNajden ? NotFound() : Forbid();
    }
}
