using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;

namespace Test.Controllers
{
    // Nadzorna plošča je dostopna samo upravljalcem in administratorjem (US-23).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class NadzornaPloscaController : Controller
    {
        private readonly INadzornaPloscaService _plosca;

        public NadzornaPloscaController(INadzornaPloscaService plosca)
        {
            _plosca = plosca;
        }

        // GET: /NadzornaPlosca
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _plosca.PridobiAsync(Izvajalec.Iz(User)));
        }
    }
}
