using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;

namespace Test.Controllers
{
    // Pregled plačil in vračilo denarja za upravljalca (US-31).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class VracilaController : Controller
    {
        private readonly IVracilaService _vracila;

        public VracilaController(IVracilaService vracila)
        {
            _vracila = vracila;
        }

        // GET: /Vracila
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _vracila.PlacilaAsync(Izvajalec.Iz(User)));
        }

        // POST: /Vracila/Vrni/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Vrni(int id)
        {
            var rezultat = await _vracila.VrniAsync(id, Izvajalec.Iz(User));
            switch (rezultat.Izid)
            {
                case IzidVracila.NiNajdeno:
                    return NotFound();
                case IzidVracila.Prepovedano:
                    return Forbid();
                case IzidVracila.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    break;
                default:
                    TempData[UporabnikiController.KljucNapake] = rezultat.Sporocilo;
                    break;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
