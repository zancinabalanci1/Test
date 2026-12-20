using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Ponavljajoča se rezervacija: preverjanje terminov in oddaja serije (US-13).
    [Authorize]
    public class PonavljajoceController : Controller
    {
        private readonly IPonavljajoceService _serije;

        public PonavljajoceController(IPonavljajoceService serije)
        {
            _serije = serije;
        }

        // GET: /Ponavljajoce?prostorId=2
        [HttpGet]
        public async Task<IActionResult> Index(int prostorId)
        {
            var danes = DateOnly.FromDateTime(DateTime.Today);
            return await Prikazi(new SerijaPodatki { ProstorId = prostorId, Od = danes.AddDays(1), Do = danes.AddDays(56) }, null);
        }

        // POST: /Ponavljajoce/Preveri
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Preveri([Bind(Prefix = nameof(PonavljajoceViewModel.Serija))] SerijaPodatki serija)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(serija, null);
            }

            var rezultat = await _serije.PreveriAsync(serija);
            return await Izid(rezultat, serija);
        }

        // POST: /Ponavljajoce/Ustvari
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ustvari([Bind(Prefix = nameof(PonavljajoceViewModel.Serija))] SerijaPodatki serija)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(serija, null);
            }

            var rezultat = await _serije.UstvariAsync(serija, User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (rezultat.Izid == IzidSerije.Uspeh)
            {
                TempData[RezervacijeController.KljucSporocila] = rezultat.Sporocilo;
                return RedirectToAction(nameof(RezervacijeController.MojeRezervacije), "Rezervacije");
            }

            return await Izid(rezultat, serija);
        }

        private async Task<IActionResult> Izid(RezultatSerije rezultat, SerijaPodatki serija)
        {
            if (rezultat.Izid == IzidSerije.NiNajden)
            {
                return NotFound();
            }

            if (rezultat.Izid == IzidSerije.Uspeh)
            {
                ViewData["Sporocilo"] = rezultat.Sporocilo;
            }
            else
            {
                ModelState.AddModelError(string.Empty, rezultat.Sporocilo);
            }

            return await Prikazi(serija, rezultat.Predogled);
        }

        private async Task<IActionResult> Prikazi(SerijaPodatki serija, PredogledSerije? predogled)
        {
            var prostor = await _serije.ProstorAsync(serija.ProstorId ?? 0);
            if (prostor is null)
            {
                return NotFound();
            }

            return View(nameof(Index), new PonavljajoceViewModel { Prostor = prostor, Serija = serija, Predogled = predogled });
        }
    }
}
