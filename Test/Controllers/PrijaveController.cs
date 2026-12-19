using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Prijava neustreznih mnenj in uporabnikov ter pregled za administratorja (US-38).
    [Authorize]
    public class PrijaveController : Controller
    {
        private readonly IPrijaveService _prijave;

        public PrijaveController(IPrijaveService prijave)
        {
            _prijave = prijave;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // POST: /Prijave/Oddaj?prostorId=1 – iz seznama ocen prostora
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Oddaj(int prostorId, PrijavaPodatki prijava)
        {
            if (!ModelState.IsValid)
            {
                TempData[RezervacijeController.KljucNapake] = string.Join(" ",
                    ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Nazaj(prostorId);
            }

            var rezultat = await _prijave.OddajAsync(UporabnikId, prijava);
            if (rezultat.Izid == IzidPrijave.NiNajdena)
            {
                return NotFound();
            }

            TempData[rezultat.Izid == IzidPrijave.Uspeh ? RacunController.KljucSporocila : RezervacijeController.KljucNapake] = rezultat.Sporocilo;
            return Nazaj(prostorId);
        }

        // GET: /Prijave?status=Resena ali /Prijave?vse=true; privzeto prijave v obravnavi
        [HttpGet]
        [Authorize(Roles = Vloge.Administrator)]
        public async Task<IActionResult> Index(StatusPrijave? status, bool vse = false)
        {
            StatusPrijave? filter = vse ? null : status ?? StatusPrijave.Odprta;
            return View(new PrijaveViewModel
            {
                Prijave = await _prijave.SeznamAsync(filter),
                Status = filter,
                Odprte = await _prijave.SteviloOdprtihAsync()
            });
        }

        // POST: /Prijave/Resi/5
        [HttpPost]
        [Authorize(Roles = Vloge.Administrator)]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resi(int id, ResitevPodatki resitev)
        {
            if (!ModelState.IsValid)
            {
                TempData[RezervacijeController.KljucNapake] = string.Join(" ",
                    ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return RedirectToAction(nameof(Index));
            }

            var rezultat = await _prijave.ResiAsync(id, resitev, UporabnikId);
            if (rezultat.Izid == IzidPrijave.NiNajdena)
            {
                return NotFound();
            }

            TempData[rezultat.Izid == IzidPrijave.Uspeh ? RacunController.KljucSporocila : RezervacijeController.KljucNapake] = rezultat.Sporocilo;
            return RedirectToAction(nameof(Index));
        }

        private RedirectToActionResult Nazaj(int prostorId) =>
            RedirectToAction(nameof(ProstoriController.Podrobnosti), "Prostori", new { id = prostorId }, "ocene");
    }
}
