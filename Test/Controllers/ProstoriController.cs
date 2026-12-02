using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    /// <summary>
    /// Pregled, iskanje in filtriranje športnih prostorov ter prikaz podrobnosti.
    /// US-06 Iskanje po lokaciji in nazivu, US-07 Filtriranje, US-08 Prikaz podrobnosti prostora.
    /// </summary>
    public class ProstoriController : Controller
    {
        private readonly IProstorService _prostorService;

        public ProstoriController(IProstorService prostorService)
        {
            _prostorService = prostorService;
        }

        // GET: /Prostori?Iskanje=...&Mesto=...&Tip=...&MaxCena=...&MinKapaciteta=...&Razvrsti=...
        [HttpGet]
        // Parameter se namenoma ne imenuje "iskanje", ker se tako imenuje tudi polje v obrazcu
        // in bi ga model binding sicer razumel kot predpono.
        public async Task<IActionResult> Index([FromQuery] IskanjeProstorov pogoji)
        {
            pogoji ??= new IskanjeProstorov();

            var model = new ProstoriIndexViewModel
            {
                Iskanje = pogoji,
                Prostori = await _prostorService.IsciAsync(pogoji),
                Mesta = await _prostorService.PridobiMestaAsync()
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

            return View(prostor);
        }
    }
}
