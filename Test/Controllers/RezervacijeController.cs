using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.Controllers
{
    /// <summary>
    /// Termini in rezervacije športnih prostorov.
    /// US-11 Koledar razpoložljivosti, US-12 Enkratna rezervacija.
    /// </summary>
    public class RezervacijeController : Controller
    {
        public const string KljucNapake = "Napaka";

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

            return View(koledar);
        }

        // POST: /Rezervacije/Rezerviraj
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rezerviraj(int prostorId, DateTime zacetek, DateOnly? od)
        {
            var uporabnikId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(uporabnikId))
            {
                return Challenge();
            }

            var rezultat = await _rezervacije.UstvariAsync(prostorId, zacetek, uporabnikId);
            if (!rezultat.Uspeh)
            {
                TempData[KljucNapake] = rezultat.Napaka;
                return RedirectToAction(nameof(Koledar), new
                {
                    id = prostorId,
                    od = od?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                });
            }

            return RedirectToAction(nameof(Potrditev), new { id = rezultat.Rezervacija!.Id });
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
    }
}
