using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    /// <summary>
    /// Strani za upravljalca: seznam njegovih prostorov, dodajanje (US-20), urejanje in brisanje (US-21).
    /// </summary>
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class UpravljanjeProstorovController : Controller
    {
        public const string KljucId = "ProstorId";

        private readonly IUpravljanjeProstorovService _upravljanje;

        public UpravljanjeProstorovController(IUpravljanjeProstorovService upravljanje)
        {
            _upravljanje = upravljanje;
        }

        // GET: /UpravljanjeProstorov
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _upravljanje.MojiProstoriAsync(Izvajalec.Iz(User)));
        }

        // GET: /UpravljanjeProstorov/Dodaj
        [HttpGet]
        public IActionResult Dodaj()
        {
            return View(new ProstorPodatki());
        }

        // POST: /UpravljanjeProstorov/Dodaj
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Dodaj(ProstorPodatki model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var prostor = await _upravljanje.UstvariAsync(model, Izvajalec.Iz(User));
            TempData[RacunController.KljucSporocila] = $"Prostor »{prostor.Naziv}« je dodan in že viden v iskanju.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /UpravljanjeProstorov/Uredi/5
        [HttpGet]
        public async Task<IActionResult> Uredi(int id)
        {
            var rezultat = await _upravljanje.PridobiAsync(id, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidProstora.Uspeh)
            {
                return Neuspeh(rezultat);
            }

            ViewData[KljucId] = id;
            return View(ProstorPodatki.Iz(rezultat.Prostor!));
        }

        // POST: /UpravljanjeProstorov/Uredi/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Uredi(int id, ProstorPodatki model)
        {
            if (!ModelState.IsValid)
            {
                ViewData[KljucId] = id;
                return View(model);
            }

            var rezultat = await _upravljanje.PosodobiAsync(id, model, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidProstora.Uspeh)
            {
                return Neuspeh(rezultat);
            }

            TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
            return RedirectToAction(nameof(Index));
        }

        // POST: /UpravljanjeProstorov/Izbrisi/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Izbrisi(int id)
        {
            var rezultat = await _upravljanje.IzbrisiAsync(id, Izvajalec.Iz(User));
            switch (rezultat.Izid)
            {
                case IzidProstora.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    break;
                case IzidProstora.Konflikt:
                    TempData[UporabnikiController.KljucNapake] = rezultat.Sporocilo;
                    break;
                default:
                    return Neuspeh(rezultat);
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Neobstoječ prostor vrne 404, tuj prostor pa stran »Dostop zavrnjen«.
        /// </summary>
        private IActionResult Neuspeh(RezultatProstora rezultat) =>
            rezultat.Izid == IzidProstora.NiNajden ? NotFound() : Forbid();
    }
}
