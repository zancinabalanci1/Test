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

        // Nadomestek storitve: zapomni si klice in vrne pripravljene odgovore.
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

            public int? ZahtevanoTrajanje { get; private set; }

            public Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId, int trajanjeUr = 1)
            {
                ZahtevanoTrajanje = trajanjeUr;
                return Task.FromResult(Rezultat);
            }

            public NovaRezervacijaViewModel? Priprava { get; set; }

            public Task<NovaRezervacijaViewModel?> PripraviRezervacijoAsync(int prostorId, DateTime zacetek) =>
                Task.FromResult(Priprava);

            public Task<Rezervacija?> PridobiAsync(int id) => Task.FromResult(ObstojecaRezervacija);

            public Task<RezultatIzracunaCene> IzracunajCenoAsync(int prostorId, DateTime zacetek, int trajanjeUr) =>
                throw new NotSupportedException();

            public MojeRezervacijeViewModel MojeRezervacije { get; } = new();
            public string? ZahtevaniUporabnik { get; private set; }
            public RezultatRezervacije RezultatPreklica { get; set; } = RezultatRezervacije.Neuspesno("Rezervacija ne obstaja.");

            public Task<MojeRezervacijeViewModel> PridobiMojeRezervacijeAsync(string uporabnikId)
            {
                ZahtevaniUporabnik = uporabnikId;
                return Task.FromResult(MojeRezervacije);
            }

            public Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId)
            {
                ZahtevaniUporabnik = uporabnikId;
                return Task.FromResult(RezultatPreklica);
            }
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
        public async Task Test_Koledar_PreteklDatum_PrikazeOpozorilo()
        {
            var controller = UstvariKontroler(new LaznaRezervacijaService());

            await controller.Koledar(3, Danes.AddDays(-1));

            StringAssert.Contains(controller.ViewData[RezervacijeController.KljucOpozorila] as string, "Pretekli datumi");
        }

        [TestMethod]
        public async Task Test_Koledar_DanasnjiAliPrihodnjiDatum_BrezOpozorila()
        {
            var controller = UstvariKontroler(new LaznaRezervacijaService());

            await controller.Koledar(3, Danes);

            Assert.IsNull(controller.ViewData[RezervacijeController.KljucOpozorila]);
        }

        // ---------- Nova (US-18, US-19) ----------

        private static NovaRezervacijaViewModel Priprava(string? napaka = null) => new()
        {
            Prostor = new SportniProstor { Id = 3, Naziv = "Dvorana" },
            Zacetek = Zdaj.AddDays(1),
            MoznaTrajanja = napaka is null ? [1, 2] : [],
            Napaka = napaka
        };

        [TestMethod]
        public async Task Test_Nova_ProstTermin_VrnePogledZIzbiroTrajanja()
        {
            var priprava = Priprava();
            var service = new LaznaRezervacijaService { Priprava = priprava };

            var rezultat = await UstvariKontroler(service).Nova(3, Zdaj.AddDays(1), Danes);

            var pogled = rezultat as ViewResult;
            Assert.IsNotNull(pogled);
            Assert.AreSame(priprava, pogled.Model);
            Assert.AreEqual(Danes, priprava.Od);
        }

        [TestMethod]
        public async Task Test_Nova_NeveljavenTermin_PreusmeriNaKoledarZNapako()
        {
            var service = new LaznaRezervacijaService { Priprava = Priprava("Izbrana ura je danes že minila.") };
            var controller = UstvariKontroler(service);

            var rezultat = await controller.Nova(3, Zdaj.AddHours(-2), new DateOnly(2026, 12, 14));

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.AreEqual(nameof(RezervacijeController.Koledar), preusmeritev.ActionName);
            Assert.AreEqual("2026-12-14", preusmeritev.RouteValues?["od"]);
            Assert.AreEqual("Izbrana ura je danes že minila.", controller.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Nova_NeobstojecProstor_VrneNotFound()
        {
            var rezultat = await UstvariKontroler(new LaznaRezervacijaService()).Nova(999, Zdaj.AddDays(1), null);

            Assert.IsInstanceOfType(rezultat, typeof(NotFoundResult));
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

            var rezultat = await UstvariKontroler(service).Rezerviraj(3, Zdaj.AddDays(1), Danes, 2);

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.AreEqual(2, service.ZahtevanoTrajanje);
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

        // ---------- MojeRezervacije (US-15) ----------

        [TestMethod]
        public async Task Test_MojeRezervacije_PrijavljenUporabnik_VrnePogledZNjegovimiRezervacijami()
        {
            var service = new LaznaRezervacijaService();

            var rezultat = await UstvariKontroler(service, "u1").MojeRezervacije();

            var pogled = rezultat as ViewResult;
            Assert.IsNotNull(pogled);
            Assert.AreSame(service.MojeRezervacije, pogled.Model);
            Assert.AreEqual("u1", service.ZahtevaniUporabnik);
        }

        [TestMethod]
        public async Task Test_MojeRezervacije_NeprijavljenUporabnik_ZahtevaPrijavo()
        {
            var rezultat = await UstvariKontroler(new LaznaRezervacijaService(), uporabnikId: null).MojeRezervacije();

            Assert.IsInstanceOfType(rezultat, typeof(ChallengeResult));
        }

        // ---------- Preklici (US-14) ----------

        [TestMethod]
        public async Task Test_Preklici_Uspesno_SporociloInPreusmeritev()
        {
            var service = new LaznaRezervacijaService
            {
                RezultatPreklica = RezultatRezervacije.Uspesno(new Rezervacija
                {
                    Id = 8,
                    Zacetek = new DateTime(2026, 12, 18, 19, 0, 0),
                    SportniProstor = new SportniProstor { Naziv = "Dvorana" }
                })
            };
            var controller = UstvariKontroler(service, "u1");

            var rezultat = await controller.Preklici(8);

            var preusmeritev = rezultat as RedirectToActionResult;
            Assert.IsNotNull(preusmeritev);
            Assert.AreEqual(nameof(RezervacijeController.MojeRezervacije), preusmeritev.ActionName);
            Assert.AreEqual("u1", service.ZahtevaniUporabnik);
            Assert.AreEqual(
                "Rezervacija #8 (Dvorana, 18. 12. 2026 19:00) je preklicana. Termin je spet prost.",
                controller.TempData[RezervacijeController.KljucSporocila]);
            Assert.IsNull(controller.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Preklici_Neuspesno_PrikazeNapako()
        {
            var controller = UstvariKontroler(new LaznaRezervacijaService(), "u1");

            var rezultat = await controller.Preklici(8);

            Assert.IsInstanceOfType(rezultat, typeof(RedirectToActionResult));
            Assert.AreEqual("Rezervacija ne obstaja.", controller.TempData[RezervacijeController.KljucNapake]);
            Assert.IsNull(controller.TempData[RezervacijeController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Preklici_NeprijavljenUporabnik_ZahtevaPrijavo()
        {
            var rezultat = await UstvariKontroler(new LaznaRezervacijaService(), uporabnikId: null).Preklici(8);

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
