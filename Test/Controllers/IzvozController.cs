using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Izvoz rezervacij v Excel za upravljalca (US-27).
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class IzvozController : Controller
    {
        private readonly IIzvozService _izvoz;

        public IzvozController(IIzvozService izvoz)
        {
            _izvoz = izvoz;
        }

        // GET: /Izvoz
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            return await Prikazi(new IzvozPodatki());
        }

        // POST: /Izvoz/Prenesi – vrne datoteko .xlsx
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prenesi([Bind(Prefix = nameof(IzvozViewModel.Izvoz))] IzvozPodatki izvoz)
        {
            if (!ModelState.IsValid)
            {
                return await Prikazi(izvoz);
            }

            var rezultat = await _izvoz.IzvoziAsync(izvoz, Izvajalec.Iz(User));
            return rezultat.Izid switch
            {
                IzidIzvoza.Uspeh => File(rezultat.Datoteka!, XlsxZapis.TipVsebine, rezultat.ImeDatoteke),
                IzidIzvoza.Prepovedano => Forbid(),
                _ => NotFound()
            };
        }

        private async Task<ViewResult> Prikazi(IzvozPodatki izvoz) =>
            View(nameof(Index), new IzvozViewModel { Prostori = await _izvoz.ProstoriAsync(Izvajalec.Iz(User)), Izvoz = izvoz });
    }
}
