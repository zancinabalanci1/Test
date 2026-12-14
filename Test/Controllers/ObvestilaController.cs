using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.Controllers
{
    /// <summary>
    /// Obvestila in opomniki o rezervacijah prijavljenega uporabnika (US-16).
    /// </summary>
    [Authorize]
    public class ObvestilaController : Controller
    {
        private readonly IObvestilaService _obvestila;

        public ObvestilaController(IObvestilaService obvestila)
        {
            _obvestila = obvestila;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /Obvestila
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _obvestila.PridobiAsync(UporabnikId));
        }

        // POST: /Obvestila/Prebrano/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prebrano(int id)
        {
            if (!await _obvestila.OznaciPrebranoAsync(id, UporabnikId))
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Obvestila/VsaPrebrana
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VsaPrebrana()
        {
            var stevilo = await _obvestila.OznaciVsaPrebranaAsync(UporabnikId);
            TempData[RacunController.KljucSporocila] = stevilo == 0
                ? "Ni neprebranih obvestil."
                : $"Vsa obvestila so označena kot prebrana ({stevilo}).";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Obvestila/Izbrisi/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Izbrisi(int id)
        {
            if (!await _obvestila.IzbrisiAsync(id, UporabnikId))
            {
                return NotFound();
            }

            TempData[RacunController.KljucSporocila] = "Obvestilo je izbrisano.";
            return RedirectToAction(nameof(Index));
        }
    }
}
