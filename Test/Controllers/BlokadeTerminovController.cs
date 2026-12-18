using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Upravljalec blokira in odblokira termine svojih prostorov (US-26).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class BlokadeTerminovController : Controller
    {
        private readonly IBlokadeTerminovService _blokade;

        public BlokadeTerminovController(IBlokadeTerminovService blokade)
        {
            _blokade = blokade;
        }

        // GET: /BlokadeTerminov/Index/5
        [HttpGet]
        public async Task<IActionResult> Index(int id)
        {
            return await Prikazi(id, new BlokadaPodatki());
        }

        // POST: /BlokadeTerminov/Dodaj/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Dodaj(int id, [Bind(Prefix = nameof(BlokadeProstoraViewModel.Nova))] BlokadaPodatki model)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(id, model);
            }

            var rezultat = await _blokade.DodajAsync(id, model, Izvajalec.Iz(User));
            switch (rezultat.Izid)
            {
                case IzidBlokade.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    return RedirectToAction(nameof(Index), new { id });
                case IzidBlokade.Neveljavno:
                case IzidBlokade.Konflikt:
                    ModelState.AddModelError(string.Empty, rezultat.Sporocilo!);
                    return await Prikazi(id, model);
                default:
                    return Neuspeh(rezultat.Izid);
            }
        }

        // POST: /BlokadeTerminov/Odstrani/5?blokadaId=3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Odstrani(int id, int blokadaId)
        {
            var rezultat = await _blokade.OdstraniAsync(id, blokadaId, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidBlokade.Uspeh)
            {
                return Neuspeh(rezultat.Izid);
            }

            TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
            return RedirectToAction(nameof(Index), new { id });
        }

        private async Task<IActionResult> Prikazi(int id, BlokadaPodatki nova)
        {
            var blokade = await _blokade.ZaUpravljalcaAsync(id, Izvajalec.Iz(User));
            if (blokade.Izid != IzidBlokade.Uspeh)
            {
                return Neuspeh(blokade.Izid);
            }

            return View(nameof(Index), new BlokadeProstoraViewModel
            {
                Prostor = blokade.Prostor!,
                Blokade = blokade.Blokade,
                Nova = nova
            });
        }

        // Neobstoječ prostor ali blokada vrne 404, tuj prostor »Dostop zavrnjen«.
        private IActionResult Neuspeh(IzidBlokade izid) =>
            izid == IzidBlokade.NiNajdena ? NotFound() : Forbid();
    }
}
