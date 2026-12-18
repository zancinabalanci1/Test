using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Spletno plačilo rezervacije (US-29).
    [Authorize]
    public class PlacilaController : Controller
    {
        private readonly IPlacilaService _placila;

        public PlacilaController(IPlacilaService placila)
        {
            _placila = placila;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /Placila
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _placila.MojaAsync(UporabnikId));
        }

        // GET: /Placila/Placaj/12
        [HttpGet]
        public async Task<IActionResult> Placaj(int id)
        {
            return await Prikazi(new PlaciloZahteva { RezervacijaId = id });
        }

        // POST: /Placila/Placaj
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Placaj([Bind(Prefix = nameof(PlaciloViewModel.Zahteva))] PlaciloZahteva zahteva)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(zahteva);
            }

            var rezultat = await _placila.PlacajAsync(zahteva, UporabnikId);
            switch (rezultat.Izid)
            {
                case IzidPlacila.Uspeh:
                    TempData[RezervacijeController.KljucSporocila] = rezultat.Sporocilo;
                    return RedirectToAction(nameof(RezervacijeController.MojeRezervacije), "Rezervacije");
                case IzidPlacila.Zavrnjeno:
                case IzidPlacila.Neveljavno:
                    ModelState.AddModelError(string.Empty, rezultat.Sporocilo);
                    return await Prikazi(zahteva);
                default:
                    return Neuspeh(rezultat);
            }
        }

        // Obrazec ostane prazen za številko kartice in CVC – teh podatkov ne vračamo v stran.
        private async Task<IActionResult> Prikazi(PlaciloZahteva zahteva)
        {
            var priprava = await _placila.PripraviAsync(zahteva.RezervacijaId, UporabnikId);
            if (priprava.Izid != IzidPlacila.Uspeh)
            {
                return Neuspeh(priprava);
            }

            zahteva.StevilkaKartice = string.Empty;
            zahteva.Cvc = string.Empty;
            ModelState.Remove($"{nameof(PlaciloViewModel.Zahteva)}.{nameof(PlaciloZahteva.StevilkaKartice)}");
            ModelState.Remove($"{nameof(PlaciloViewModel.Zahteva)}.{nameof(PlaciloZahteva.Cvc)}");
            return View(nameof(Placaj), new PlaciloViewModel { Rezervacija = priprava.Rezervacija!, Zahteva = zahteva });
        }

        // Neobstoječa ali tuja rezervacija vrne 404, sicer se vrnemo na Moje rezervacije z napako.
        private IActionResult Neuspeh(RezultatPlacila rezultat)
        {
            if (rezultat.Izid == IzidPlacila.NiNajdena)
            {
                return NotFound();
            }

            TempData[RezervacijeController.KljucNapake] = rezultat.Sporocilo;
            return RedirectToAction(nameof(RezervacijeController.MojeRezervacije), "Rezervacije");
        }
    }
}
