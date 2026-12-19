using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Upravljalec ureja delovni čas in cenik svojega prostora (US-22).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class UrnikController : Controller
    {
        private readonly IUrnikService _urnik;

        public UrnikController(IUrnikService urnik)
        {
            _urnik = urnik;
        }

        // GET: /Urnik/Index/5
        [HttpGet]
        public async Task<IActionResult> Index(int id)
        {
            return await Prikazi(id, null, null);
        }

        // POST: /Urnik/Shrani/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Shrani(int id, [Bind(Prefix = nameof(UrnikViewModel.Urnik))] UrnikPodatki urnik)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(id, urnik, null);
            }

            return await Izid(await _urnik.ShraniUrnikAsync(id, urnik, Izvajalec.Iz(User)), id, urnik, null);
        }

        // POST: /Urnik/DodajCeno/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DodajCeno(int id, [Bind(Prefix = nameof(UrnikViewModel.NovaCena))] CenovnoObdobjePodatki cena)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(id, null, cena);
            }

            return await Izid(await _urnik.DodajCenoAsync(id, cena, Izvajalec.Iz(User)), id, null, cena);
        }

        // POST: /Urnik/UrediCeno/5?cenaId=3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UrediCeno(int id, int cenaId, CenovnoObdobjePodatki cena)
        {
            if (!ModelState.IsValid)
            {
                TempData[UporabnikiController.KljucNapake] = string.Join(" ",
                    ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return RedirectToAction(nameof(Index), new { id });
            }

            var rezultat = await _urnik.PosodobiCenoAsync(id, cenaId, cena, Izvajalec.Iz(User));
            return Preusmeri(rezultat, id);
        }

        // POST: /Urnik/OdstraniCeno/5?cenaId=3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OdstraniCeno(int id, int cenaId)
        {
            return Preusmeri(await _urnik.OdstraniCenoAsync(id, cenaId, Izvajalec.Iz(User)), id);
        }

        // Uspeh preusmeri na stran, napako v podatkih prikaže v obrazcu.
        private async Task<IActionResult> Izid(RezultatUrnika rezultat, int id, UrnikPodatki? urnik, CenovnoObdobjePodatki? cena)
        {
            switch (rezultat.Izid)
            {
                case IzidUrnika.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    return RedirectToAction(nameof(Index), new { id });
                case IzidUrnika.Neveljavno:
                case IzidUrnika.Konflikt:
                    ModelState.AddModelError(string.Empty, rezultat.Sporocilo);
                    return await Prikazi(id, urnik, cena);
                default:
                    return Neuspeh(rezultat.Izid);
            }
        }

        private IActionResult Preusmeri(RezultatUrnika rezultat, int id)
        {
            switch (rezultat.Izid)
            {
                case IzidUrnika.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    break;
                case IzidUrnika.Neveljavno:
                case IzidUrnika.Konflikt:
                    TempData[UporabnikiController.KljucNapake] = rezultat.Sporocilo;
                    break;
                default:
                    return Neuspeh(rezultat.Izid);
            }

            return RedirectToAction(nameof(Index), new { id });
        }

        private async Task<IActionResult> Prikazi(int id, UrnikPodatki? urnik, CenovnoObdobjePodatki? cena)
        {
            var rezultat = await _urnik.PridobiAsync(id, Izvajalec.Iz(User));
            if (rezultat.Izid != IzidUrnika.Uspeh)
            {
                return Neuspeh(rezultat.Izid);
            }

            var model = new UrnikViewModel
            {
                Prostor = rezultat.Prostor!,
                Urnik = urnik ?? UrnikPodatki.Iz(rezultat.Prostor!)
            };
            if (cena is not null)
            {
                model.NovaCena = cena;
            }

            return View(nameof(Index), model);
        }

        // Neobstoječ prostor ali cena vrne 404, tuj prostor »Dostop zavrnjen«.
        private IActionResult Neuspeh(IzidUrnika izid) =>
            izid == IzidUrnika.NiNajden ? NotFound() : Forbid();
    }
}
