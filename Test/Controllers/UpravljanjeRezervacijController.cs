using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    /// <summary>
    /// Upravljalec pregleduje rezervacije svojih prostorov ter jih potrjuje ali zavrača (US-24).
    /// </summary>
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class UpravljanjeRezervacijController : Controller
    {
        private readonly IUpravljanjeRezervacijService _upravljanje;

        public UpravljanjeRezervacijController(IUpravljanjeRezervacijService upravljanje)
        {
            _upravljanje = upravljanje;
        }

        // GET: /UpravljanjeRezervacij?vse=true
        [HttpGet]
        public async Task<IActionResult> Index(bool vse = false)
        {
            return View(new RezervacijeZaUpravljalcaViewModel
            {
                SamoCakajoce = !vse,
                Rezervacije = await _upravljanje.PrihajajoceAsync(Izvajalec.Iz(User), samoCakajoce: !vse)
            });
        }

        // POST: /UpravljanjeRezervacij/Potrdi/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Potrdi(int id, bool vse = false)
        {
            return Izid(await _upravljanje.PotrdiAsync(id, Izvajalec.Iz(User)), vse);
        }

        // POST: /UpravljanjeRezervacij/Zavrni/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Zavrni(int id, string? razlog, bool vse = false)
        {
            return Izid(await _upravljanje.ZavrniAsync(id, razlog, Izvajalec.Iz(User)), vse);
        }

        private IActionResult Izid(RezultatOdlocitve rezultat, bool vse)
        {
            switch (rezultat.Izid)
            {
                case IzidOdlocitve.NiNajdena:
                    return NotFound();
                case IzidOdlocitve.Prepovedano:
                    return Forbid();
                case IzidOdlocitve.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    break;
                default:
                    TempData[UporabnikiController.KljucNapake] = rezultat.Sporocilo;
                    break;
            }

            return RedirectToAction(nameof(Index), new { vse });
        }
    }
}
