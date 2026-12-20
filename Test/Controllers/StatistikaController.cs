using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Statistika zasedenosti je dostopna samo upravljalcem in administratorjem (US-40).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class StatistikaController : Controller
    {
        private readonly IStatistikaService _statistika;

        public StatistikaController(IStatistikaService statistika)
        {
            _statistika = statistika;
        }

        // GET: /Statistika?ProstorId=2&Od=2026-12-01&Do=2026-12-31
        [HttpGet]
        public async Task<IActionResult> Index(StatistikaPodatki podatki)
        {
            var kdo = Izvajalec.Iz(User);
            var model = new StatistikaViewModel { Prostori = await _statistika.ProstoriAsync(kdo), Podatki = podatki };
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var rezultat = await _statistika.PridobiAsync(podatki, kdo);
            if (rezultat.Izid == IzidProstora.Prepovedano)
            {
                return Forbid();
            }

            if (rezultat.Izid == IzidProstora.NiNajden)
            {
                return NotFound();
            }

            model.Statistika = rezultat.Statistika;
            return View(model);
        }
    }
}
