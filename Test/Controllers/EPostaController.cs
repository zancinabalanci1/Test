using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.Controllers
{
    // Poslana potrdila in obvestila po e-pošti (US-33).
    [Authorize]
    public class EPostaController : Controller
    {
        private readonly IEPostaService _eposta;

        public EPostaController(IEPostaService eposta)
        {
            _eposta = eposta;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /EPosta
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return View(await _eposta.SeznamAsync(UporabnikId));
        }

        // GET: /EPosta/Podrobnosti/5
        [HttpGet]
        public async Task<IActionResult> Podrobnosti(int id)
        {
            var sporocilo = await _eposta.PridobiAsync(id, UporabnikId);
            return sporocilo is null ? NotFound() : View(sporocilo);
        }
    }
}
