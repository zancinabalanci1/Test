using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class UporabnikiControllerTests
    {
        private sealed class LaznoUpravljanje : IUpravljanjeUporabnikovService
        {
            public IReadOnlyList<UporabnikVrstica> Seznam { get; set; } =
            [
                new("u1", "Ana Novak", "ana@primer.si", Vloge.Uporabnik, true, new DateTime(2026, 12, 1)),
                new("u2", "Peter Kos", "peter@primer.si", Vloge.Uporabnik, false, new DateTime(2026, 12, 2))
            ];
            public UporabnikPodrobnostiViewModel? Podrobnosti { get; set; } = new() { Id = "u1", Ime = "Ana", Priimek = "Novak" };
            public RezultatUpravljanja Rezultat { get; set; } = RezultatUpravljanja.Uspesno("Shranjeno.");

            public (string? Iskanje, string? Vloga, bool? Aktiven) PrejetiFiltri { get; private set; }
            public string? PrejetiId { get; private set; }
            public string? PrejetaVloga { get; private set; }
            public bool? PrejetaAktivnost { get; private set; }
            public string? PrejetiIzvajalec { get; private set; }

            public Task<IReadOnlyList<UporabnikVrstica>> SeznamAsync(string? iskanje, string? vloga, bool? aktiven)
            {
                PrejetiFiltri = (iskanje, vloga, aktiven);
                return Task.FromResult(Seznam);
            }

            public Task<UporabnikPodrobnostiViewModel?> PodrobnostiAsync(string? id)
            {
                PrejetiId = id;
                return Task.FromResult(Podrobnosti);
            }

            public Task<RezultatUpravljanja> SpremeniVlogoAsync(string? id, string vloga, string izvajalecId)
            {
                (PrejetiId, PrejetaVloga, PrejetiIzvajalec) = (id, vloga, izvajalecId);
                return Task.FromResult(Rezultat);
            }

            public Task<RezultatUpravljanja> NastaviAktivnostAsync(string? id, bool aktiven, string izvajalecId)
            {
                (PrejetiId, PrejetaAktivnost, PrejetiIzvajalec) = (id, aktiven, izvajalecId);
                return Task.FromResult(Rezultat);
            }
        }

        private sealed class LazniTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

            public void SaveTempData(HttpContext context, IDictionary<string, object> values)
            {
            }
        }

        private static UporabnikiController UstvariKontroler(LaznoUpravljanje upravljanje, string? prijavljenId = "admin")
        {
            var identiteta = prijavljenId is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, prijavljenId)], "Test");
            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identiteta) };

            return new UporabnikiController(upravljanje)
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, new LazniTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontroler_DostopenSamoAdministratorju()
        {
            var avtorizacija = typeof(UporabnikiController).GetCustomAttribute<AuthorizeAttribute>();

            Assert.IsNotNull(avtorizacija);
            Assert.AreEqual(Vloge.Administrator, avtorizacija.Roles);
        }

        [TestMethod]
        public async Task Test_Index_PosredujeFiltreInVrneSeznam()
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = UstvariKontroler(upravljanje);

            var rezultat = await controller.Index("ana", Vloge.Uporabnik, false) as ViewResult;

            var model = rezultat?.Model as UporabnikiSeznamViewModel;
            Assert.IsNotNull(model);
            Assert.AreEqual(("ana", Vloge.Uporabnik, (bool?)false), upravljanje.PrejetiFiltri);
            Assert.AreEqual("ana", model.Iskanje);
            Assert.AreEqual(Vloge.Uporabnik, model.Vloga);
            Assert.IsFalse(model.Aktiven);
            Assert.HasCount(2, model.Uporabniki);
            Assert.AreEqual(1, model.SteviloAktivnih);
            Assert.AreEqual(1, model.SteviloDeaktiviranih);
        }

        [TestMethod]
        public async Task Test_Podrobnosti_NeobstojecUporabnik_NotFound()
        {
            var controller = UstvariKontroler(new LaznoUpravljanje { Podrobnosti = null });

            Assert.IsInstanceOfType<NotFoundResult>(await controller.Podrobnosti("x"));
        }

        [TestMethod]
        [DataRow("admin", false)]
        [DataRow("u1", true)]
        public async Task Test_Podrobnosti_OznaciLastenRacun(string prijavljenId, bool lasten)
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = UstvariKontroler(upravljanje, prijavljenId);

            var rezultat = await controller.Podrobnosti("u1") as ViewResult;

            var model = rezultat?.Model as UporabnikPodrobnostiViewModel;
            Assert.IsNotNull(model);
            Assert.AreEqual("u1", upravljanje.PrejetiId);
            Assert.AreEqual(lasten, model.JeTrenutniUporabnik);
        }

        [TestMethod]
        public async Task Test_SpremeniVlogo_Uspeh_SporociloInNazajNaPodrobnosti()
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = UstvariKontroler(upravljanje);

            var rezultat = await controller.SpremeniVlogo("u1", Vloge.Upravljalec) as RedirectToActionResult;

            Assert.IsNotNull(rezultat);
            Assert.AreEqual(nameof(UporabnikiController.Podrobnosti), rezultat.ActionName);
            Assert.AreEqual("u1", rezultat.RouteValues?["id"]);
            Assert.AreEqual(Vloge.Upravljalec, upravljanje.PrejetaVloga);
            Assert.AreEqual("admin", upravljanje.PrejetiIzvajalec);
            Assert.AreEqual("Shranjeno.", controller.TempData[RacunController.KljucSporocila]);
            Assert.IsNull(controller.TempData[UporabnikiController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_SpremeniVlogo_Zavrnjeno_NapakaVTempData()
        {
            var upravljanje = new LaznoUpravljanje { Rezultat = RezultatUpravljanja.Zavrnjeno("Ne gre.") };
            var controller = UstvariKontroler(upravljanje);

            var rezultat = await controller.SpremeniVlogo("u1", Vloge.Upravljalec);

            Assert.IsInstanceOfType<RedirectToActionResult>(rezultat);
            Assert.AreEqual("Ne gre.", controller.TempData[UporabnikiController.KljucNapake]);
            Assert.IsNull(controller.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_SpremeniVlogo_NeobstojecUporabnik_NotFound()
        {
            var controller = UstvariKontroler(new LaznoUpravljanje { Rezultat = RezultatUpravljanja.Neobstojec });

            Assert.IsInstanceOfType<NotFoundResult>(await controller.SpremeniVlogo("x", Vloge.Upravljalec));
        }

        [TestMethod]
        public async Task Test_Deaktiviraj_PosljeNeaktivno()
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = UstvariKontroler(upravljanje);

            var rezultat = await controller.Deaktiviraj("u2") as RedirectToActionResult;

            Assert.AreEqual("u2", rezultat?.RouteValues?["id"]);
            Assert.AreEqual("u2", upravljanje.PrejetiId);
            Assert.IsFalse(upravljanje.PrejetaAktivnost);
            Assert.AreEqual("admin", upravljanje.PrejetiIzvajalec);
        }

        [TestMethod]
        public async Task Test_Aktiviraj_PosljeAktivno()
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = UstvariKontroler(upravljanje);

            await controller.Aktiviraj("u2");

            Assert.IsTrue(upravljanje.PrejetaAktivnost);
        }

        [TestMethod]
        public async Task Test_BrezPrijave_IzvajalecJePrazen()
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = UstvariKontroler(upravljanje, prijavljenId: null);

            await controller.Deaktiviraj("u2");

            Assert.AreEqual(string.Empty, upravljanje.PrejetiIzvajalec);
        }

        [TestMethod]
        public void Test_PodrobnostiViewModel_PrazniPodatki()
        {
            var model = new UporabnikPodrobnostiViewModel();

            Assert.AreEqual(string.Empty, model.PolnoIme);
            Assert.AreEqual(string.Empty, model.Zacetnice);
        }
    }
}
