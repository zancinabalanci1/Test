using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.Controllers
{
    /// <summary>
    /// Termini in rezervacije športnih prostorov.
    /// US-11 Koledar razpoložljivosti, US-12 Enkratna rezervacija,
    /// US-14 Preklic rezervacije, US-15 Pregled in zgodovina rezervacij,
    /// US-18 Preprečevanje rezervacij iz preteklosti, US-19 Omejevanje časa rezervacije.
    /// </summary>
    public class RezervacijeController : Controller
    {
        public const string KljucNapake = "Napaka";
        public const string KljucSporocila = "Sporocilo";
        public const string KljucOpozorila = "Opozorilo";

        private readonly IRezervacijaService _rezervacije;
        private readonly TimeProvider _cas;

        public RezervacijeController(IRezervacijaService rezervacije, TimeProvider cas)
        {
            _rezervacije = rezervacije;
            _cas = cas;
        }

        // GET: /Rezervacije/Koledar/5?od=2026-12-14
        [HttpGet]
        public async Task<IActionResult> Koledar(int id, DateOnly? od)
        {
            var danes = DateOnly.FromDateTime(_cas.GetLocalNow().DateTime);

            // Preteklih tednov ne prikazujemo – najzgodnejši začetek je današnji dan.
            var zacetniDan = od is DateOnly izbran && izbran > danes ? izbran : danes;

            var koledar = await _rezervacije.PridobiKoledarAsync(id, zacetniDan);
            if (koledar is null)
            {
                return NotFound();
            }

            // US-18: preteklih dni ni mogoče izbrati – uporabnika na to opozorimo.
            if (od is DateOnly zahtevan && zahtevan < danes)
            {
                ViewData[KljucOpozorila] = "Pretekli datumi niso na voljo za rezervacijo, zato je prikazan koledar od danes naprej.";
            }

            return View(koledar);
        }

        // GET: /Rezervacije/Nova?prostorId=5&zacetek=2026-12-14T18:00
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Nova(int prostorId, DateTime zacetek, DateOnly? od)
        {
            var model = await _rezervacije.PripraviRezervacijoAsync(prostorId, zacetek);
            if (model is null)
            {
                return NotFound();
            }

            if (model.Napaka is not null)
            {
                TempData[KljucNapake] = model.Napaka;
                return RedirectToAction(nameof(Koledar), new { id = prostorId, od = VIso(od) });
            }

            model.Od = od;
            return View(model);
        }

        // POST: /Rezervacije/Rezerviraj
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rezerviraj(int prostorId, DateTime zacetek, DateOnly? od, int trajanje = 1)
        {
            var uporabnikId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(uporabnikId))
            {
                return Challenge();
            }

            var rezultat = await _rezervacije.UstvariAsync(prostorId, zacetek, uporabnikId, trajanje);
            if (!rezultat.Uspeh)
            {
                TempData[KljucNapake] = rezultat.Napaka;
                return RedirectToAction(nameof(Koledar), new { id = prostorId, od = VIso(od) });
            }

            return RedirectToAction(nameof(Potrditev), new { id = rezultat.Rezervacija!.Id });
        }

        // GET: /Rezervacije/MojeRezervacije
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> MojeRezervacije()
        {
            var uporabnikId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(uporabnikId))
            {
                return Challenge();
            }

            return View(await _rezervacije.PridobiMojeRezervacijeAsync(uporabnikId));
        }

        // POST: /Rezervacije/Preklici/12
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Preklici(int id)
        {
            var uporabnikId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(uporabnikId))
            {
                return Challenge();
            }

            var rezultat = await _rezervacije.PrekliciAsync(id, uporabnikId);
            if (rezultat.Uspeh)
            {
                var r = rezultat.Rezervacija!;
                TempData[KljucSporocila] =
                    $"Rezervacija #{r.Id} ({r.SportniProstor!.Naziv}, {r.Zacetek.ToString("d. M. yyyy HH:mm", CultureInfo.InvariantCulture)}) je preklicana. Termin je spet prost.";
            }
            else
            {
                TempData[KljucNapake] = rezultat.Napaka;
            }

            return RedirectToAction(nameof(MojeRezervacije));
        }

        // GET: /Rezervacije/Potrditev/12
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Potrditev(int id)
        {
            var uporabnikId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var rezervacija = await _rezervacije.PridobiAsync(id);

            // Uporabnik vidi samo svoje rezervacije.
            if (rezervacija is null || rezervacija.UporabnikId != uporabnikId)
            {
                return NotFound();
            }

            return View(rezervacija);
        }

        private static string? VIso(DateOnly? datum) =>
            datum?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
