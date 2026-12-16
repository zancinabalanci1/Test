using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Seznam, iskanje, filtri in podrobnosti prostorov (US-06, US-07, US-08).
    public class ProstoriController : Controller
    {
        private readonly IProstorService _prostorService;
        private readonly ISlikeProstorovService _slike;

        public ProstoriController(IProstorService prostorService, ISlikeProstorovService slike)
        {
            _prostorService = prostorService;
            _slike = slike;
        }

        // GET: /Prostori?Iskanje=...&Mesto=...&Tip=...&MaxCena=...&MinKapaciteta=...&ProstDne=...&ProstOb=...&Razvrsti=...
        [HttpGet]
        // Drugačno ime od polja v obrazcu, sicer ga model binding vzame za predpono.
        public async Task<IActionResult> Index([FromQuery] IskanjeProstorov pogoji)
        {
            pogoji ??= new IskanjeProstorov();
            var prostori = await _prostorService.IsciAsync(pogoji);

            var model = new ProstoriIndexViewModel
            {
                Iskanje = pogoji,
                Prostori = prostori,
                Mesta = await _prostorService.PridobiMestaAsync(),
                NaslovneSlike = await _slike.NaslovneAsync(prostori.Select(p => p.Id).ToList())
            };

            return View(model);
        }

        // GET: /Prostori/Podrobnosti/5
        [HttpGet]
        public async Task<IActionResult> Podrobnosti(int? id)
        {
            if (id is null)
            {
                return NotFound();
            }

            var prostor = await _prostorService.PridobiAsync(id.Value);
            if (prostor is null)
            {
                return NotFound();
            }

            return View(new PodrobnostiProstoraViewModel
            {
                Prostor = prostor,
                Slike = await _slike.IdjiAsync(prostor.Id),
                Razpolozljivost = await _prostorService.PridobiRazpolozljivostAsync(prostor)
            });
        }

        // GET: /Prostori/Slika/3 – fotografija prostora (US-08)
        [HttpGet]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
        public async Task<IActionResult> Slika(int id)
        {
            var slika = await _slike.PridobiAsync(id);
            if (slika is null)
            {
                return NotFound();
            }

            // Brskalnik naj ne ugiba vrste vsebine.
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(slika.Vsebina, slika.VrstaVsebine);
        }
    }
}
