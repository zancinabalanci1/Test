using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Test.Services;

namespace Test.ViewComponents
{
    /// <summary>
    /// Zvonček v meniju s številom neprebranih obvestil (US-16).
    /// </summary>
    public class ZvoncekObvestilViewComponent : ViewComponent
    {
        private readonly IObvestilaService _obvestila;

        public ZvoncekObvestilViewComponent(IObvestilaService obvestila)
        {
            _obvestila = obvestila;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var uporabnikId = UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(uporabnikId))
            {
                return Content(string.Empty);
            }

            return View(await _obvestila.SteviloNeprebranihAsync(uporabnikId));
        }
    }
}
