using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Oddaja in izbris ocene prostora (US-34); ocene so prikazane v podrobnostih prostora.
    [Authorize]
    public class OceneController : Controller
    {
        private readonly IOceneService _ocene;

        public OceneController(IOceneService ocene)
        {
            _ocene = ocene;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // POST: /Ocene/Oddaj/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Oddaj(int id, OcenaPodatki ocena)
        {
            if (!ModelState.IsValid)
            {
                TempData[RezervacijeController.KljucNapake] = string.Join(" ",
                    ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return Nazaj(id);
            }

            var rezultat = await _ocene.OddajAsync(id, UporabnikId, ocena);
            switch (rezultat.Izid)
            {
                case IzidOcene.NiNajden:
                    return NotFound();
                case IzidOcene.NiUpravicen:
                    TempData[RezervacijeController.KljucNapake] = rezultat.Sporocilo;
                    break;
                default:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    break;
            }

            return Nazaj(id);
        }

        // POST: /Ocene/Izbrisi/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Izbrisi(int id)
        {
            if (!await _ocene.IzbrisiAsync(id, UporabnikId))
            {
                return NotFound();
            }

            TempData[RacunController.KljucSporocila] = "Vaša ocena je izbrisana.";
            return Nazaj(id);
        }

        private RedirectToActionResult Nazaj(int id) =>
            RedirectToAction(nameof(ProstoriController.Podrobnosti), "Prostori", new { id }, "ocene");
    }
}
