using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;

namespace Test.Controllers
{
    // Pregled izplačil za upravljalce in administratorje (US-32).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class IzplacilaController : Controller
    {
        private readonly IIzplacilaService _izplacila;

        public IzplacilaController(IIzplacilaService izplacila)
        {
            _izplacila = izplacila;
        }

        // GET: /Izplacila
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _izplacila.PridobiAsync(Izvajalec.Iz(User)));
        }
    }
}
