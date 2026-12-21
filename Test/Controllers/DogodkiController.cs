using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Javni športni dogodki: seznam za vse, ustvarjanje, objava in prijava za prijavljene (US-37).
    [Authorize]
    public class DogodkiController : Controller
    {
        public const string KljucSporocila = "SporociloDogodka";
        public const string KljucNapake = "NapakaDogodka";

        private readonly IDogodkiService _dogodki;

        public DogodkiController(IDogodkiService dogodki)
        {
            _dogodki = dogodki;
        }

        private Izvajalec Kdo => Izvajalec.Iz(User);

        // GET: /Dogodki
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            return View(await _dogodki.JavniAsync(Kdo.Id));
        }

        // GET: /Dogodki/Moji
        [HttpGet]
        public async Task<IActionResult> Moji()
        {
            return View(await _dogodki.MojiAsync(Kdo.Id));
        }

        // GET: /Dogodki/Podrobnosti/5
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Podrobnosti(int id)
        {
            var rezultat = await _dogodki.PodrobnostiAsync(id, Kdo);
            return rezultat.Izid == IzidDogodka.Uspeh
                ? View(new DogodekViewModel { Dogodek = rezultat.Dogodek!, Udelezenci = rezultat.Udelezenci })
                : NotFound();
        }

        // GET: /Dogodki/Nov
        [HttpGet]
        public IActionResult Nov()
        {
            return View(new DogodekPodatki());
        }

        // POST: /Dogodki/Nov
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Nov(DogodekPodatki podatki)
        {
            if (!ModelState.IsValid)
            {
                return View(podatki);
            }

            var rezultat = await _dogodki.UstvariAsync(Kdo.Id, podatki);
            if (rezultat.Izid != IzidDogodka.Uspeh)
            {
                ModelState.AddModelError(nameof(DogodekPodatki.Zacetek), rezultat.Sporocilo!);
                return View(podatki);
            }

            TempData[KljucSporocila] = podatki.Objavi
                ? "Dogodek je objavljen in uporabniki se nanj že lahko prijavijo."
                : "Dogodek je shranjen kot osnutek. Objavite ga, ko bo pripravljen.";
            return RedirectToAction(nameof(Podrobnosti), new { id = rezultat.Dogodek!.Id });
        }

        // POST: /Dogodki/Objavi/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Objavi(int id)
        {
            return Odziv(await _dogodki.ObjaviAsync(id, Kdo), id, "Dogodek je objavljen in uporabniki se nanj že lahko prijavijo.");
        }

        // POST: /Dogodki/Prijava/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prijava(int id)
        {
            return Odziv(await _dogodki.PrijaviAsync(id, Kdo.Id), id, "Uspešno ste se prijavili na dogodek.");
        }

        // POST: /Dogodki/Odjava/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Odjava(int id)
        {
            return Odziv(await _dogodki.OdjaviAsync(id, Kdo.Id), id, "Odjavili ste se z dogodka.");
        }

        private IActionResult Odziv(RezultatDogodka rezultat, int id, string sporocilo)
        {
            if (rezultat.Izid == IzidDogodka.Prepovedano)
            {
                return Forbid();
            }

            if (rezultat.Izid == IzidDogodka.NiNajden && rezultat.Sporocilo == DogodkiService.NeobstojecDogodek)
            {
                return NotFound();
            }

            if (rezultat.Izid == IzidDogodka.Uspeh)
            {
                TempData[KljucSporocila] = sporocilo;
            }
            else
            {
                TempData[KljucNapake] = rezultat.Sporocilo;
            }

            return RedirectToAction(nameof(Podrobnosti), new { id });
        }
    }
}
