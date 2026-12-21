using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Pregled revizijske sledi je dovoljen samo administratorju (US-41).
    [Authorize(Roles = Vloge.Administrator)]
    public class DnevnikController : Controller
    {
        private readonly IDnevnikService _dnevnik;

        public DnevnikController(IDnevnikService dnevnik)
        {
            _dnevnik = dnevnik;
        }

        // GET: /Dnevnik?Iskanje=rezervacije&Od=2026-12-01&Do=2026-12-31&SamoNeuspesni=true&Stran=2
        [HttpGet]
        public async Task<IActionResult> Index(DnevnikFilter filter)
        {
            return View(new DnevnikViewModel
            {
                Filter = filter,
                Rezultat = ModelState.IsValid ? await _dnevnik.PregledAsync(filter) : null
            });
        }
    }
}
