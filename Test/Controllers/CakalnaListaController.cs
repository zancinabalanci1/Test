using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Moja čakalna lista: prijava na zaseden termin, mesto v vrsti in odstranitev (US-17).
    [Authorize]
    public class CakalnaListaController : Controller
    {
        private readonly ICakalnaListaService _lista;

        public CakalnaListaController(ICakalnaListaService lista)
        {
            _lista = lista;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // GET: /CakalnaLista
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _lista.MojeAsync(UporabnikId));
        }

        // POST: /CakalnaLista/Prijavi – iz koledarja razpoložljivosti
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prijavi(CakalnaListaPodatki podatki)
        {
            if (!ModelState.IsValid)
            {
                TempData[RezervacijeController.KljucNapake] = string.Join(" ",
                    ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return RedirectToAction(nameof(Index));
            }

            var rezultat = await _lista.PrijaviAsync(UporabnikId, podatki);
            if (rezultat.Izid == IzidCakalneListe.NiNajden)
            {
                return NotFound();
            }

            TempData[rezultat.Izid == IzidCakalneListe.Uspeh ? RezervacijeController.KljucSporocila : RezervacijeController.KljucNapake] = rezultat.Sporocilo;
            return RedirectToAction(nameof(Index));
        }

        // POST: /CakalnaLista/Odstrani/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Odstrani(int id)
        {
            if (!await _lista.OdstraniAsync(id, UporabnikId))
            {
                return NotFound();
            }

            TempData[RezervacijeController.KljucSporocila] = "Odstranjeni ste s čakalne liste.";
            return RedirectToAction(nameof(Index));
        }
    }
}
