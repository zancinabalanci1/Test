using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Models;
using Test.Services;
using Test.ViewModels;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class RacunControllerTests
    {
        private sealed class LaznaUporabnikiService : IUporabnikiService
        {
            public RezultatRegistracije Registracija { get; set; } =
                new(IdentityResult.Success, new ApplicationUser { Id = "u1", Ime = "Ana" });
            public ProfilViewModel? Profil { get; set; } = new()
            {
                Email = "ana@primer.si",
                Ime = "Ana",
                Priimek = "Novak",
                VlogeUporabnika = [Vloge.Uporabnik],
                Ustvarjen = new DateTime(2026, 12, 1)
            };
            public IdentityResult? Posodobitev { get; set; } = IdentityResult.Success;
            public bool Deaktiviran { get; set; }
            public string? ZahtevaniId { get; private set; }
            public ProfilViewModel? PrejetiProfil { get; private set; }

            public Task<RezultatRegistracije> RegistrirajAsync(RegistracijaViewModel podatki) => Task.FromResult(Registracija);

            public Task<ProfilViewModel?> PridobiProfilAsync(string uporabnikId)
            {
                ZahtevaniId = uporabnikId;
                return Task.FromResult(Profil);
            }

            public Task<IdentityResult?> PosodobiProfilAsync(string uporabnikId, ProfilViewModel podatki)
            {
                PrejetiProfil = podatki;
                return Task.FromResult(Posodobitev);
            }

            public Task<bool> JeDeaktiviranAsync(string email) => Task.FromResult(Deaktiviran);
        }

        private sealed class LaznaPrijavaService : IPrijavaService
        {
            public IdentitySignInResult Rezultat { get; set; } = IdentitySignInResult.Success;
            public ApplicationUser? Prijavljen { get; private set; }
            public bool Odjavljen { get; private set; }

            public Task<IdentitySignInResult> PrijaviZGeslomAsync(string email, string geslo, bool zapomniSi) =>
                Task.FromResult(Rezultat);

            public Task PrijaviAsync(ApplicationUser uporabnik)
            {
                Prijavljen = uporabnik;
                return Task.CompletedTask;
            }

            public Task OdjaviAsync()
            {
                Odjavljen = true;
                return Task.CompletedTask;
            }
        }

        private sealed class LazniUrlHelper : IUrlHelper
        {
            public ActionContext ActionContext { get; } = new();

            public bool IsLocalUrl(string? url) => url is not null && url.StartsWith('/') && !url.StartsWith("//");

            public string? Action(UrlActionContext actionContext) => null;

            public string? Content(string? contentPath) => contentPath;

            public string? Link(string? routeName, object? values) => null;

            public string? RouteUrl(UrlRouteContext routeContext) => null;
        }

        private sealed class LazniTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

            public void SaveTempData(HttpContext context, IDictionary<string, object> values)
            {
            }
        }

        private static RacunController UstvariKontroler(
            LaznaUporabnikiService uporabniki, LaznaPrijavaService prijava, string? uporabnikId = "u1")
        {
            var identiteta = uporabnikId is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, uporabnikId)], "Test");
            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identiteta) };

            return new RacunController(uporabniki, prijava, new LaznaVerifikacija())
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, new LazniTempDataProvider()),
                Url = new LazniUrlHelper()
            };
        }

        private static RegistracijaViewModel Registracija(string? returnUrl = null) => new()
        {
            Ime = "Ana",
            Priimek = "Novak",
            Email = "ana@primer.si",
            Geslo = "geslo123",
            PotrditevGesla = "geslo123",
            ReturnUrl = returnUrl
        };

        // ---------- Registracija (US-01) ----------

        [TestMethod]
        public void Test_Registracija_Get_VrnePrazenObrazecZReturnUrl()
        {
            var rezultat = UstvariKontroler(new(), new()).Registracija("/Prostori") as ViewResult;

            Assert.IsNotNull(rezultat);
            Assert.AreEqual("/Prostori", (rezultat.Model as RegistracijaViewModel)?.ReturnUrl);
        }

        [TestMethod]
        public async Task Test_Registracija_Uspesna_PrijaviInPreusmeriNaDomacoStran()
        {
            var prijava = new LaznaPrijavaService();
            var controller = UstvariKontroler(new LaznaUporabnikiService(), prijava);

            var rezultat = await controller.Registracija(Registracija());

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.AreEqual("Index", preusmeritev.ActionName);
            Assert.AreEqual("Home", preusmeritev.ControllerName);
            Assert.AreEqual("u1", prijava.Prijavljen?.Id);
            Assert.AreEqual("Registracija je uspela. Dobrodošli, Ana! Povezavo smo poslali.", controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Registracija_UspesnaZLokalnimReturnUrl_VrneNaPrejsnjoStran()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService(), new LaznaPrijavaService());

            var rezultat = await controller.Registracija(Registracija("/Rezervacije/Koledar/1"));

            Assert.AreEqual("/Rezervacije/Koledar/1", (rezultat as LocalRedirectResult)?.Url);
        }

        [TestMethod]
        public async Task Test_Registracija_ZunanjiReturnUrl_PreusmeriNaDomacoStran()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService(), new LaznaPrijavaService());

            var rezultat = await controller.Registracija(Registracija("https://zlonamerna-stran.si"));

            Assert.IsInstanceOfType(rezultat, typeof(RedirectToActionResult));
        }

        [TestMethod]
        public async Task Test_Registracija_NapakaIdentity_PrikazeNapakoVObrazcu()
        {
            var uporabniki = new LaznaUporabnikiService
            {
                Registracija = new(IdentityResult.Failed(new IdentityError { Code = "DuplicateEmail", Description = "Uporabnik že obstaja." }), null)
            };
            var prijava = new LaznaPrijavaService();
            var controller = UstvariKontroler(uporabniki, prijava);

            var rezultat = await controller.Registracija(Registracija());

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
            Assert.AreEqual("Uporabnik že obstaja.", controller.ModelState[string.Empty]?.Errors.Single().ErrorMessage);
            Assert.IsNull(prijava.Prijavljen);
        }

        [TestMethod]
        public async Task Test_Registracija_NeveljavenObrazec_PonovnoPrikazeObrazec()
        {
            var prijava = new LaznaPrijavaService();
            var controller = UstvariKontroler(new LaznaUporabnikiService(), prijava);
            controller.ModelState.AddModelError(nameof(RegistracijaViewModel.Ime), "Ime je obvezno.");

            var rezultat = await controller.Registracija(Registracija());

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
            Assert.IsNull(prijava.Prijavljen);
        }

        // ---------- Prijava in odjava (US-02) ----------

        [TestMethod]
        public void Test_Prijava_Get_VrneObrazecZReturnUrl()
        {
            var rezultat = UstvariKontroler(new(), new()).Prijava("/Rezervacije/MojeRezervacije") as ViewResult;

            Assert.AreEqual("/Rezervacije/MojeRezervacije", (rezultat?.Model as PrijavaViewModel)?.ReturnUrl);
        }

        [TestMethod]
        public async Task Test_Prijava_PravilniPodatki_PreusmeriNaReturnUrl()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService(), new LaznaPrijavaService());

            var rezultat = await controller.Prijava(new PrijavaViewModel
            {
                Email = "ana@primer.si",
                Geslo = "geslo123",
                ReturnUrl = "/Rezervacije/MojeRezervacije"
            });

            Assert.AreEqual("/Rezervacije/MojeRezervacije", (rezultat as LocalRedirectResult)?.Url);
        }

        [TestMethod]
        public async Task Test_Prijava_NapacnoGeslo_PrikazeNapako()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService(), new LaznaPrijavaService { Rezultat = IdentitySignInResult.Failed });

            var rezultat = await controller.Prijava(new PrijavaViewModel { Email = "ana@primer.si", Geslo = "narobe" });

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
            Assert.AreEqual("Napačen e-poštni naslov ali geslo.", controller.ModelState[string.Empty]?.Errors.Single().ErrorMessage);
        }

        [TestMethod]
        public async Task Test_Prijava_ZaklenjenRacun_PrikazeOpozorilo()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService(), new LaznaPrijavaService { Rezultat = IdentitySignInResult.LockedOut });

            await controller.Prijava(new PrijavaViewModel { Email = "ana@primer.si", Geslo = "narobe" });

            StringAssert.Contains(controller.ModelState[string.Empty]?.Errors.Single().ErrorMessage, "začasno zaklenjen");
        }

        [TestMethod]
        public async Task Test_Prijava_DeaktiviranRacun_ZavrnePrijavo()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService { Deaktiviran = true }, new LaznaPrijavaService());

            var rezultat = await controller.Prijava(new PrijavaViewModel { Email = "ana@primer.si", Geslo = "geslo123" });

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
            StringAssert.Contains(controller.ModelState[string.Empty]?.Errors.Single().ErrorMessage, "deaktiviran");
        }

        [TestMethod]
        public async Task Test_Prijava_NeveljavenObrazec_PonovnoPrikazeObrazec()
        {
            var controller = UstvariKontroler(new LaznaUporabnikiService(), new LaznaPrijavaService());
            controller.ModelState.AddModelError(nameof(PrijavaViewModel.Email), "E-poštni naslov je obvezen.");

            var rezultat = await controller.Prijava(new PrijavaViewModel());

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
        }

        [TestMethod]
        public async Task Test_Odjava_OdjaviInPreusmeriNaDomacoStran()
        {
            var prijava = new LaznaPrijavaService();
            var controller = UstvariKontroler(new LaznaUporabnikiService(), prijava);

            var rezultat = await controller.Odjava();

            Assert.IsTrue(prijava.Odjavljen);
            Assert.AreEqual("Index", (rezultat as RedirectToActionResult)?.ActionName);
            Assert.AreEqual("Uspešno ste se odjavili.", controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public void Test_DostopZavrnjen_VrnePogled()
        {
            Assert.IsInstanceOfType(UstvariKontroler(new(), new()).DostopZavrnjen(), typeof(ViewResult));
        }

        // ---------- Profil (US-04) ----------

        [TestMethod]
        public async Task Test_Profil_Get_VrneOsebnePodatkePrijavljenegaUporabnika()
        {
            var uporabniki = new LaznaUporabnikiService();

            var rezultat = await UstvariKontroler(uporabniki, new LaznaPrijavaService(), "u7").Profil() as ViewResult;

            Assert.IsNotNull(rezultat);
            Assert.AreSame(uporabniki.Profil, rezultat.Model);
            Assert.AreEqual("u7", uporabniki.ZahtevaniId);
        }

        [TestMethod]
        public async Task Test_Profil_GetBrezUporabnika_VrneNotFound()
        {
            var uporabniki = new LaznaUporabnikiService { Profil = null };

            var rezultat = await UstvariKontroler(uporabniki, new LaznaPrijavaService(), uporabnikId: null).Profil();

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
            Assert.AreEqual(string.Empty, uporabniki.ZahtevaniId);
        }

        [TestMethod]
        public async Task Test_Profil_Post_Uspesno_ShraniInPreusmeri()
        {
            var uporabniki = new LaznaUporabnikiService();
            var controller = UstvariKontroler(uporabniki, new LaznaPrijavaService());
            var model = new ProfilViewModel { Ime = "Anja", Priimek = "Kovač", Telefon = "041 123 456" };

            var rezultat = await controller.Profil(model);

            Assert.AreEqual(nameof(RacunController.Profil), (rezultat as RedirectToActionResult)?.ActionName);
            Assert.AreSame(model, uporabniki.PrejetiProfil);
            Assert.AreEqual("Osebni podatki so shranjeni.", controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Profil_Post_NeveljavniPodatki_PrikazeObrazecZDopolnjenimiPodatki()
        {
            var uporabniki = new LaznaUporabnikiService();
            var controller = UstvariKontroler(uporabniki, new LaznaPrijavaService());
            controller.ModelState.AddModelError(nameof(ProfilViewModel.Ime), "Ime je obvezno.");
            var model = new ProfilViewModel { Ime = "", Priimek = "Novak" };

            var rezultat = await controller.Profil(model) as ViewResult;

            Assert.IsNotNull(rezultat);
            var prikazan = rezultat.Model as ProfilViewModel;
            Assert.AreEqual("ana@primer.si", prikazan?.Email);
            CollectionAssert.AreEqual(new[] { Vloge.Uporabnik }, prikazan?.VlogeUporabnika.ToArray());
            Assert.IsNull(uporabniki.PrejetiProfil);
        }

        [TestMethod]
        public async Task Test_Profil_Post_NapakaIdentity_PrikazeNapako()
        {
            var uporabniki = new LaznaUporabnikiService
            {
                Posodobitev = IdentityResult.Failed(new IdentityError { Code = "X", Description = "Napaka pri shranjevanju." })
            };
            var controller = UstvariKontroler(uporabniki, new LaznaPrijavaService());

            var rezultat = await controller.Profil(new ProfilViewModel { Ime = "Ana", Priimek = "Novak" });

            Assert.IsInstanceOfType(rezultat, typeof(ViewResult));
            Assert.AreEqual("Napaka pri shranjevanju.", controller.ModelState[string.Empty]?.Errors.Single().ErrorMessage);
        }

        [TestMethod]
        public async Task Test_Profil_Post_NeobstojecUporabnik_VrneNotFound()
        {
            var uporabniki = new LaznaUporabnikiService { Posodobitev = null };

            var rezultat = await UstvariKontroler(uporabniki, new LaznaPrijavaService()).Profil(new ProfilViewModel { Ime = "A", Priimek = "B" });

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
        }

        [TestMethod]
        public async Task Test_Profil_Post_NeveljavnoInUporabnikIzbrisan_VrneVneseniModel()
        {
            var uporabniki = new LaznaUporabnikiService { Profil = null };
            var controller = UstvariKontroler(uporabniki, new LaznaPrijavaService());
            controller.ModelState.AddModelError(nameof(ProfilViewModel.Ime), "Ime je obvezno.");
            var model = new ProfilViewModel { Ime = "", Priimek = "Novak" };

            var rezultat = await controller.Profil(model) as ViewResult;

            Assert.AreSame(model, rezultat?.Model);
        }
    }
}
