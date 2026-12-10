using System.Security.Claims;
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
    public sealed class RezervacijeControllerTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 30, 0);
        private static readonly DateOnly Danes = DateOnly.FromDateTime(Zdaj);

        /// <summary>
        /// Nadomestek storitve: zapomni si klice in vrne pripravljene odgovore.
        /// </summary>
        private sealed class LaznaRezervacijaService : IRezervacijaService
        {
            public bool ProstorObstaja { get; set; } = true;
            public DateOnly? ZahtevaniDan { get; private set; }
            public RezultatRezervacije Rezultat { get; set; } = RezultatRezervacije.Neuspesno("napaka");
            public Rezervacija? ObstojecaRezervacija { get; set; }

            public Task<KoledarViewModel?> PridobiKoledarAsync(int prostorId, DateOnly zacetniDan, int steviloDni = 7)
            {
                ZahtevaniDan = zacetniDan;
                KoledarViewModel? koledar = ProstorObstaja
                    ? new KoledarViewModel
                    {
                        Prostor = new SportniProstor { Id = prostorId, Naziv = "Dvorana" },
                        ZacetniDan = zacetniDan,
                        Dnevi = [new DanKoledarja(zacetniDan, [])]
                    }
                    : null;
                return Task.FromResult(koledar);
            }

            public Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId) =>
                Task.FromResult(Rezultat);

            public Task<Rezervacija?> PridobiAsync(int id) => Task.FromResult(ObstojecaRezervacija);
        }

        private sealed class LazniTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

            public void SaveTempData(HttpContext context, IDictionary<string, object> values)
            {
            }
        }

        private static RezervacijeController UstvariKontroler(LaznaRezervacijaService service, string? uporabnikId = "u1")
        {
            var identiteta = uporabnikId is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, uporabnikId)], "Test");
            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identiteta) };

            return new RezervacijeController(service, new FiksniCas(Zdaj))
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, new LazniTempDataProvider())
            };
        }

        // ---------- Koledar (US-11) ----------

        [TestMethod]
        public async Task Test_Koledar_BrezDatuma_PrikazeOdDanes()
        {
            var service = new LaznaRezervacijaService();

            var rezultat = await UstvariKontroler(service).Koledar(3, null);

            var pogled = rezultat as ViewResult;
            Assert.IsNotNull(pogled);
            Assert.IsInstanceOfType(pogled.Model, typeof(KoledarViewModel));
            Assert.AreEqual(Danes, service.ZahtevaniDan);
        }

        [TestMethod]
        public async Task Test_Koledar_PreteklDatum_PrikazeOdDanes()
        {
            var service = new LaznaRezervacijaService();

            await UstvariKontroler(service).Koledar(3, Danes.AddDays(-10));

            Assert.AreEqual(Danes, service.ZahtevaniDan);
        }

        [TestMethod]
        public async Task Test_Koledar_PrihodnjiDatum_PrikazeOdIzbranegaDne()
        {
            var service = new LaznaRezervacijaService();

            await UstvariKontroler(service).Koledar(3, Danes.AddDays(5));

            Assert.AreEqual(Danes.AddDays(5), service.ZahtevaniDan);
        }

        [TestMethod]
        public async Task Test_Koledar_NeobstojecProstor_VrneNotFound()
        {
            var service = new LaznaRezervacijaService { ProstorObstaja = false };

            var rezultat = await UstvariKontroler(service).Koledar(999, null);

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
        }

        // ---------- Rezerviraj (US-12) ----------

        [TestMethod]
        public async Task Test_Rezerviraj_Uspesno_PreusmeriNaPotrditev()
        {
            var service = new LaznaRezervacijaService
            {
                Rezultat = RezultatRezervacije.Uspesno(new Rezervacija { Id = 17 })
            };

            var rezultat = await UstvariKontroler(service).Rezerviraj(3, Zdaj.AddDays(1), Danes);

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.AreEqual(nameof(RezervacijeController.Potrditev), preusmeritev.ActionName);
            Assert.AreEqual(17, preusmeritev.RouteValues?["id"]);
        }

        [TestMethod]
        public async Task Test_Rezerviraj_Neuspesno_PreusmeriNaKoledarZNapako()
        {
            var service = new LaznaRezervacijaService
            {
                Rezultat = RezultatRezervacije.Neuspesno("Izbrani termin je že zaseden.")
            };
            var controller = UstvariKontroler(service);

            var rezultat = await controller.Rezerviraj(3, Zdaj.AddDays(1), new DateOnly(2026, 12, 21));

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.AreEqual(nameof(RezervacijeController.Koledar), preusmeritev.ActionName);
            Assert.AreEqual(3, preusmeritev.RouteValues?["id"]);
            Assert.AreEqual("2026-12-21", preusmeritev.RouteValues?["od"]);
            Assert.AreEqual("Izbrani termin je že zaseden.", controller.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Rezerviraj_NeuspesnoBrezDatuma_PreusmeriNaTaTeden()
        {
            var controller = UstvariKontroler(new LaznaRezervacijaService());

            var rezultat = await controller.Rezerviraj(3, Zdaj.AddDays(1), null);

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.IsNull(preusmeritev.RouteValues?["od"]);
        }

        [TestMethod]
        public async Task Test_Rezerviraj_NeprijavljenUporabnik_ZahtevaPrijavo()
        {
            var rezultat = await UstvariKontroler(new LaznaRezervacijaService(), uporabnikId: null)
                .Rezerviraj(3, Zdaj.AddDays(1), null);

            Assert.IsInstanceOfType(rezultat, typeof(ChallengeResult));
        }

        // ---------- Potrditev ----------

        [TestMethod]
        public async Task Test_Potrditev_LastnaRezervacija_VrnePogled()
        {
            var rezervacija = new Rezervacija { Id = 5, UporabnikId = "u1" };
            var service = new LaznaRezervacijaService { ObstojecaRezervacija = rezervacija };

            var rezultat = await UstvariKontroler(service).Potrditev(5);

            var pogled = rezultat as ViewResult;
            Assert.IsNotNull(pogled);
            Assert.AreSame(rezervacija, pogled.Model);
        }

        [TestMethod]
        public async Task Test_Potrditev_TujaRezervacija_VrneNotFound()
        {
            var service = new LaznaRezervacijaService
            {
                ObstojecaRezervacija = new Rezervacija { Id = 5, UporabnikId = "nekdo-drug" }
            };

            var rezultat = await UstvariKontroler(service).Potrditev(5);

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
        }

        [TestMethod]
        public async Task Test_Potrditev_NeobstojecaRezervacija_VrneNotFound()
        {
            var rezultat = await UstvariKontroler(new LaznaRezervacijaService()).Potrditev(5);

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
        }
    }
}
