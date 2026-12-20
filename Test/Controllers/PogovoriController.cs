using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Neposredno sporočanje med uporabnikom in upravljalcem prostora (US-35).
    [Authorize]
    public class PogovoriController : Controller
    {
        public const string KljucNapake = "NapakaPogovora";
        public const string Konec = "konec";

        private readonly IPogovoriService _pogovori;

        public PogovoriController(IPogovoriService pogovori)
        {
            _pogovori = pogovori;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // GET: /Pogovori
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _pogovori.MojiAsync(UporabnikId));
        }

        // GET: /Pogovori/Pogovor/5
        [HttpGet]
        public async Task<IActionResult> Pogovor(int id)
        {
            var rezultat = await _pogovori.OdpriAsync(id, UporabnikId);
            return rezultat.Izid switch
            {
                IzidPogovora.Uspeh => View(new PogovorViewModel { Pogovor = rezultat.Pogovor! }),
                IzidPogovora.Prepovedano => Forbid(),
                _ => NotFound()
            };
        }

        // POST: /Pogovori/Poslji/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Poslji(int id, [Bind(Prefix = nameof(PogovorViewModel.Sporocilo))] SporociloPodatki sporocilo)
        {
            if (!ModelState.IsValid)
            {
                TempData[KljucNapake] = PrvaNapaka();
                return RedirectToAction(nameof(Pogovor), null, new { id }, Konec);
            }

            var rezultat = await _pogovori.PosljiAsync(id, UporabnikId, sporocilo);
            return rezultat.Izid switch
            {
                IzidPogovora.Uspeh => RedirectToAction(nameof(Pogovor), null, new { id }, Konec),
                IzidPogovora.Prepovedano => Forbid(),
                _ => NotFound()
            };
        }

        // POST: /Pogovori/Zacni/5 – z obrazca na strani športnega prostora
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Zacni(int id, SporociloPodatki sporocilo)
        {
            var nazaj = RedirectToAction(nameof(ProstoriController.Podrobnosti), "Prostori", new { id });
            if (!ModelState.IsValid)
            {
                TempData[RezervacijeController.KljucNapake] = PrvaNapaka();
                return nazaj;
            }

            var rezultat = await _pogovori.ZacniAsync(UporabnikId, new ZacetekPogovora { ProstorId = id, Besedilo = sporocilo.Besedilo });
            if (rezultat.Izid == IzidPogovora.Uspeh)
            {
                return RedirectToAction(nameof(Pogovor), null, new { id = rezultat.Pogovor!.Id }, Konec);
            }

            if (rezultat.Izid == IzidPogovora.NiNajden)
            {
                return NotFound();
            }

            TempData[RezervacijeController.KljucNapake] = rezultat.Sporocilo;
            return nazaj;
        }

        private string PrvaNapaka() => ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
    }
}
