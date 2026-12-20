using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Upravljalec ročno vnese rezervacijo za svoj prostor (US-25).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class RocniVnosController : Controller
    {
        private readonly IRocniVnosService _vnos;

        public RocniVnosController(IRocniVnosService vnos)
        {
            _vnos = vnos;
        }

        // GET: /RocniVnos?prostorId=2
        [HttpGet]
        public async Task<IActionResult> Index(int? prostorId)
        {
            return await Prikazi(new RocniVnosPodatki { ProstorId = prostorId });
        }

        // POST: /RocniVnos/Vnesi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Vnesi([Bind(Prefix = nameof(RocniVnosViewModel.Vnos))] RocniVnosPodatki vnos)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(vnos);
            }

            var rezultat = await _vnos.VnesiAsync(vnos, Izvajalec.Iz(User));
            switch (rezultat.Izid)
            {
                case IzidRocnegaVnosa.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    return RedirectToAction(nameof(UpravljanjeRezervacijController.Index), "UpravljanjeRezervacij", new { vse = true });
                case IzidRocnegaVnosa.Prepovedano:
                    return Forbid();
                default:
                    ModelState.AddModelError(string.Empty, rezultat.Sporocilo);
                    return await Prikazi(vnos);
            }
        }

        private async Task<ViewResult> Prikazi(RocniVnosPodatki vnos) =>
            View(nameof(Index), new RocniVnosViewModel { Prostori = await _vnos.ProstoriAsync(Izvajalec.Iz(User)), Vnos = vnos });
    }
}
