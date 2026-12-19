using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers
{
    // Registracija, prijava, odjava in profil (US-01, US-02, US-04).
    public class RacunController : Controller
    {
        public const string KljucSporocila = "Sporocilo";

        private readonly IUporabnikiService _uporabniki;
        private readonly IPrijavaService _prijava;
        private readonly IVerifikacijaService _verifikacija;

        public RacunController(IUporabnikiService uporabniki, IPrijavaService prijava, IVerifikacijaService verifikacija)
        {
            _uporabniki = uporabniki;
            _prijava = prijava;
            _verifikacija = verifikacija;
        }

        // ---------- Registracija (US-01) ----------

        // GET: /Racun/Registracija
        [HttpGet]
        public IActionResult Registracija(string? returnUrl = null)
        {
            return View(new RegistracijaViewModel { ReturnUrl = returnUrl });
        }

        // POST: /Racun/Registracija
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Registracija(RegistracijaViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var rezultat = await _uporabniki.RegistrirajAsync(model);
            if (!rezultat.Rezultat.Succeeded)
            {
                foreach (var napaka in rezultat.Rezultat.Errors)
                {
                    ModelState.AddModelError(string.Empty, napaka.Description);
                }

                return View(model);
            }

            // Potrditvena povezava za e-poštni naslov (US-05).
            var poslano = await _verifikacija.PosljiAsync(rezultat.Uporabnik!.Id, VerifikacijaService.Osnova(Request));
            await _prijava.PrijaviAsync(rezultat.Uporabnik!);
            TempData[KljucSporocila] = $"Registracija je uspela. Dobrodošli, {rezultat.Uporabnik!.Ime}! {poslano.Sporocilo}";
            return PreusmeriNazaj(model.ReturnUrl);
        }

        // ---------- Prijava in odjava (US-02) ----------

        // GET: /Racun/Prijava
        [HttpGet]
        public IActionResult Prijava(string? returnUrl = null)
        {
            return View(new PrijavaViewModel { ReturnUrl = returnUrl });
        }

        // POST: /Racun/Prijava
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Prijava(PrijavaViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (await _uporabniki.JeDeaktiviranAsync(model.Email))
            {
                ModelState.AddModelError(string.Empty, "Vaš račun je deaktiviran. Obrnite se na administratorja.");
                return View(model);
            }

            var rezultat = await _prijava.PrijaviZGeslomAsync(model.Email, model.Geslo, model.ZapomniSi);
            if (rezultat.Succeeded)
            {
                return PreusmeriNazaj(model.ReturnUrl);
            }

            ModelState.AddModelError(string.Empty, rezultat.IsLockedOut
                ? "Zaradi preveč napačnih poskusov je račun začasno zaklenjen. Poskusite znova čez nekaj minut."
                : "Napačen e-poštni naslov ali geslo.");
            return View(model);
        }

        // POST: /Racun/Odjava
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Odjava()
        {
            await _prijava.OdjaviAsync();
            TempData[KljucSporocila] = "Uspešno ste se odjavili.";
            return RedirectToAction(nameof(HomeController.Index), "Home");
        }

        // GET: /Racun/DostopZavrnjen
        [HttpGet]
        public IActionResult DostopZavrnjen()
        {
            return View();
        }

        // ---------- Osebni podatki (US-04) ----------

        // GET: /Racun/Profil
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profil()
        {
            var profil = await _uporabniki.PridobiProfilAsync(TrenutniUporabnikId());
            if (profil is null)
            {
                return NotFound();
            }

            return View(profil);
        }

        // POST: /Racun/Profil
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profil(ProfilViewModel model)
        {
            var uporabnikId = TrenutniUporabnikId();

            if (!ModelState.IsValid)
            {
                return View(await DopolniProfil(uporabnikId, model));
            }

            var rezultat = await _uporabniki.PosodobiProfilAsync(uporabnikId, model);
            if (rezultat is null)
            {
                return NotFound();
            }

            if (!rezultat.Succeeded)
            {
                foreach (var napaka in rezultat.Errors)
                {
                    ModelState.AddModelError(string.Empty, napaka.Description);
                }

                return View(await DopolniProfil(uporabnikId, model));
            }

            TempData[KljucSporocila] = "Osebni podatki so shranjeni.";
            return RedirectToAction(nameof(Profil));
        }

        private string TrenutniUporabnikId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // Ob napaki ponovno prikažemo podatke, ki jih uporabnik ne ureja.
        private async Task<ProfilViewModel> DopolniProfil(string uporabnikId, ProfilViewModel model)
        {
            var shranjen = await _uporabniki.PridobiProfilAsync(uporabnikId);
            if (shranjen is not null)
            {
                model.Email = shranjen.Email;
                model.VlogeUporabnika = shranjen.VlogeUporabnika;
                model.Ustvarjen = shranjen.Ustvarjen;
            }

            return model;
        }

        // Vrne uporabnika nazaj, a samo znotraj naše strani.
        private IActionResult PreusmeriNazaj(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction(nameof(HomeController.Index), "Home");
        }
    }
}
