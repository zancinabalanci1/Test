using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    /// <summary>
    /// Upravljalec nalaga in briše fotografije svojih prostorov (US-08).
    /// </summary>
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class SlikeProstorovController : Controller
    {
        private readonly ISlikeProstorovService _slike;

        public SlikeProstorovController(ISlikeProstorovService slike)
        {
            _slike = slike;
        }

        // GET: /SlikeProstorov/Index/5
        [HttpGet]
        public async Task<IActionResult> Index(int id)
        {
            var rezultat = await _slike.ZaUpravljalcaAsync(id, Izvajalec.Iz(User));
            return rezultat.Izid switch
            {
                IzidSlike.NiNajdena => NotFound(),
                IzidSlike.Prepovedano => Forbid(),
                _ => View(new SlikeProstoraViewModel { Prostor = rezultat.Prostor!, Slike = rezultat.Slike })
            };
        }

        // POST: /SlikeProstorov/Dodaj/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(5 * 1024 * 1024)]
        public async Task<IActionResult> Dodaj(int id, IFormFile? datoteka)
        {
            byte[] vsebina = [];
            if (datoteka is not null && datoteka.Length <= SlikeProstorovService.NajvecjaVelikost)
            {
                using var tok = new MemoryStream();
                await datoteka.CopyToAsync(tok);
                vsebina = tok.ToArray();
            }
            else if (datoteka is not null)
            {
                // Prevelike datoteke ne beremo v pomnilnik – servis jo zavrne že po velikosti.
                vsebina = new byte[SlikeProstorovService.NajvecjaVelikost + 1];
            }

            return Izid(await _slike.DodajAsync(id, datoteka?.FileName ?? string.Empty, vsebina, Izvajalec.Iz(User)));
        }

        // POST: /SlikeProstorov/Izbrisi/3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Izbrisi(int id)
        {
            return Izid(await _slike.IzbrisiAsync(id, Izvajalec.Iz(User)));
        }

        private IActionResult Izid(RezultatSlike rezultat)
        {
            switch (rezultat.Izid)
            {
                case IzidSlike.NiNajdena:
                    return NotFound();
                case IzidSlike.Prepovedano:
                    return Forbid();
                case IzidSlike.Uspeh:
                    TempData[RacunController.KljucSporocila] = rezultat.Sporocilo;
                    break;
                default:
                    TempData[UporabnikiController.KljucNapake] = rezultat.Sporocilo;
                    break;
            }

            return RedirectToAction(nameof(Index), new { id = rezultat.ProstorId });
        }
    }
}
