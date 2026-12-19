using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Pravila uporabe in pomembne informacije ob rezervaciji (US-36).
    [TestClass]
    public sealed class PravilaTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static PravilaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, bool aktiven = true)
        {
            var prostor = baza.Dodaj("Tabor", aktiven: aktiven);
            prostor.UpravljalecId = "marko";
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static PravilaPodatki Podatki(string? pravila, string? informacije = null) =>
            new() { PravilaUporabe = pravila, PomembneInformacije = informacije };

        // ---------- Pomožne funkcije ----------

        [TestMethod]
        public void Test_Ocisti()
        {
            Assert.IsNull(PravilaService.Ocisti(null));
            Assert.IsNull(PravilaService.Ocisti(" \r\n "));
            Assert.AreEqual("Copati.\nBrez hrane.", PravilaService.Ocisti("  Copati. \r\n\r\n   Brez hrane.  \n"));
            CollectionAssert.AreEqual(new[] { "A", "B" }, PravilaService.Vrstice("A\n\nB").ToArray());
            Assert.IsEmpty(PravilaService.Vrstice(null));
        }

        [TestMethod]
        public void Test_PodatkiInDto()
        {
            var prostor = new SportniProstor { Id = 3, Naziv = "Tabor", PravilaUporabe = "P", PomembneInformacije = "I", PravilaPosodobljena = Zdaj };

            var podatki = PravilaPodatki.Iz(prostor);

            Assert.AreEqual("P", podatki.PravilaUporabe);
            Assert.AreEqual("I", podatki.PomembneInformacije);
            Assert.AreEqual(new PravilaDto(3, "Tabor", "P", "I", Zdaj), PravilaDto.Iz(prostor));
            Assert.IsNotNull(new PravilaViewModel().Pravila);
        }

        // ---------- Besedilo v potrdilu ----------

        private static Rezervacija Rezervacija(SportniProstor prostor) => new()
        {
            Id = 7,
            SportniProstor = prostor,
            UporabnikId = "ana",
            Zacetek = new DateTime(2026, 12, 17, 18, 0, 0),
            Konec = new DateTime(2026, 12, 17, 19, 0, 0),
            Status = StatusRezervacije.NeObdelana
        };

        [TestMethod]
        public void Test_Informacije_BrezPravil()
        {
            var prostor = new SportniProstor { Naziv = "Tabor", Kapaciteta = 60, DelovniCasOd = new(16, 0), DelovniCasDo = new(22, 0) };

            Assert.AreEqual(
                "Pomembne informacije o prostoru\nDelovni čas na dan rezervacije: 16:00 – 22:00\nKapaciteta: do 60 oseb\n\n",
                EPostaBesedila.InformacijeOProstoru(Rezervacija(prostor)));
        }

        [TestMethod]
        public void Test_Informacije_UpostevaUrnikDneva()
        {
            var prostor = new SportniProstor
            {
                Naziv = "Tabor", Kapaciteta = 60,
                PravilaUporabe = "Copati.", PomembneInformacije = "Vhod A.\r\nParkirišče B.",
                DelovniDnevi = [new DelovniDan { Dan = DneviTedna.Četrtek, Od = new(17, 0), Do = new(20, 0) }]
            };

            var besedilo = EPostaBesedila.InformacijeOProstoru(Rezervacija(prostor));

            Assert.AreEqual(
                "Pomembne informacije o prostoru\nDelovni čas na dan rezervacije: 17:00 – 20:00\nKapaciteta: do 60 oseb\n" +
                "Vhod A.\nParkirišče B.\n\nPravila uporabe prostora\n– Copati.\n\n",
                besedilo);
        }

        [TestMethod]
        [DataRow(VrstaObvestila.Oddana, true)]
        [DataRow(VrstaObvestila.Potrjena, true)]
        [DataRow(VrstaObvestila.Zavrnjena, false)]
        [DataRow(VrstaObvestila.Preklicana, false)]
        public void Test_PravilaSamoObOddajiInPotrditvi(VrstaObvestila vrsta, bool vsebuje)
        {
            var prostor = new SportniProstor { Naziv = "Tabor", Naslov = "N", Mesto = "M", PravilaUporabe = "Copati." };

            var e = EPostaBesedila.Ustvari(Rezervacija(prostor), vrsta, "ana@demo.si", "Ana", Zdaj);

            Assert.AreEqual(vsebuje, e.Besedilo.Contains("Pravila uporabe prostora\n– Copati."));
            Assert.AreEqual(vsebuje, e.Besedilo.Contains("Pomembne informacije o prostoru"));
        }

        [TestMethod]
        public async Task Test_OddanaRezervacija_PotrdiloVsebujePravila()
        {
            using var baza = new TestnaBaza();
            var prostor = Prostor(baza);
            prostor.PravilaUporabe = "Samo v copatih.";
            baza.Kontekst.Users.Add(new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana" });
            baza.Kontekst.SaveChanges();
            var rezervacija = Rezervacija(prostor);
            rezervacija.SportniProstorId = prostor.Id;
            rezervacija.Zacetek = new DateTime(2026, 12, 17, 10, 0, 0);
            rezervacija.Konec = rezervacija.Zacetek.AddHours(1);
            baza.Kontekst.Rezervacije.Add(rezervacija);

            await EPostaBesedila.DodajAsync(baza.Kontekst, rezervacija, VrstaObvestila.Oddana, Zdaj);
            await baza.Kontekst.SaveChangesAsync();

            StringAssert.Contains(baza.Kontekst.EPostnaSporocila.Single().Besedilo, "Pravila uporabe prostora\n– Samo v copatih.");
        }

        // ---------- Servis ----------

        [TestMethod]
        public async Task Test_Javna()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            var zaprt = Prostor(baza, aktiven: false);

            Assert.AreEqual(tabor.Id, (await Service(baza).JavnaAsync(tabor.Id))!.Id);
            Assert.IsNull(await Service(baza).JavnaAsync(zaprt.Id));
            Assert.IsNull(await Service(baza).JavnaAsync(999));
        }

        [TestMethod]
        public async Task Test_Pridobi_Dostop()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            var service = Service(baza);

            Assert.AreEqual(IzidPravil.Uspeh, (await service.PridobiAsync(tabor.Id, Marko)).Izid);
            Assert.AreEqual(IzidPravil.Uspeh, (await service.PridobiAsync(tabor.Id, Admin)).Izid);
            var tuj = await service.PridobiAsync(tabor.Id, Luka);
            Assert.AreEqual(IzidPravil.Prepovedano, tuj.Izid);
            Assert.AreEqual(RezultatProstora.Tuj.Sporocilo, tuj.Sporocilo);
            var neobstojec = await service.PridobiAsync(999, Marko);
            Assert.AreEqual(IzidPravil.NiNajden, neobstojec.Izid);
            Assert.AreEqual("Prostor ne obstaja.", neobstojec.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Shrani()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);

            var rezultat = await Service(baza).ShraniAsync(tabor.Id, Podatki("  Copati.\r\n\r\nBrez hrane. ", " Vhod A. "), Marko);

            Assert.AreEqual(IzidPravil.Uspeh, rezultat.Izid);
            Assert.AreEqual("Pravila za »Tabor« so shranjena. Uporabniki jih bodo prejeli v potrdilu ob vsaki novi rezervaciji.", rezultat.Sporocilo);
            var shranjen = baza.Kontekst.SportniProstori.Single();
            Assert.AreEqual("Copati.\nBrez hrane.", shranjen.PravilaUporabe);
            Assert.AreEqual("Vhod A.", shranjen.PomembneInformacije);
            Assert.AreEqual(Zdaj, shranjen.PravilaPosodobljena);
        }

        [TestMethod]
        public async Task Test_Shrani_OdstraniPravila()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            tabor.PravilaUporabe = "Copati.";
            baza.Kontekst.SaveChanges();

            var rezultat = await Service(baza).ShraniAsync(tabor.Id, Podatki(" ", null), Admin);

            Assert.AreEqual("Pravila za »Tabor« so odstranjena. Potrdila rezervacij bodo vsebovala le osnovne podatke o prostoru.", rezultat.Sporocilo);
            Assert.IsNull(baza.Kontekst.SportniProstori.Single().PravilaUporabe);
        }

        [TestMethod]
        public async Task Test_Shrani_Neuspesno()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            var service = Service(baza);

            Assert.AreEqual(IzidPravil.Prepovedano, (await service.ShraniAsync(tabor.Id, Podatki("X"), Luka)).Izid);
            Assert.AreEqual(IzidPravil.NiNajden, (await service.ShraniAsync(999, Podatki("X"), Marko)).Izid);
            Assert.IsNull(baza.Kontekst.SportniProstori.Single().PravilaUporabe);
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.ShraniAsync(tabor.Id, null!, Marko));
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaPravila : IPravilaService
        {
            public SportniProstor Prostor { get; } = new() { Id = 5, Naziv = "Tabor", PravilaUporabe = "Copati." };
            public RezultatPravil? Pridobi { get; set; }
            public RezultatPravil? Shrani { get; set; }
            public bool Javen { get; set; } = true;
            public int Shranjeno { get; private set; }

            public Task<SportniProstor?> JavnaAsync(int prostorId) => Task.FromResult(Javen ? Prostor : null);

            public Task<RezultatPravil> PridobiAsync(int prostorId, Izvajalec kdo) =>
                Task.FromResult(Pridobi ?? new RezultatPravil(IzidPravil.Uspeh, string.Empty, Prostor));

            public Task<RezultatPravil> ShraniAsync(int prostorId, PravilaPodatki podatki, Izvajalec kdo)
            {
                Shranjeno++;
                return Task.FromResult(Shrani ?? new RezultatPravil(IzidPravil.Uspeh, "Shranjeno.", Prostor));
            }
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
        };

        private static PravilaController Kontroler(LaznaPravila pravila)
        {
            var http = Http();
            return new PravilaController(pravila)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator", typeof(PravilaController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            Assert.AreEqual("Upravljalec,Administrator", typeof(PravilaApiController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            Assert.IsNotNull(typeof(PravilaApiController).GetMethod(nameof(PravilaApiController.Pravila))!.GetCustomAttribute<AllowAnonymousAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var pravila = new LaznaPravila();

            var view = (ViewResult)await Kontroler(pravila).Index(5);

            var model = (PravilaViewModel)view.Model!;
            Assert.AreEqual("Index", view.ViewName);
            Assert.AreSame(pravila.Prostor, model.Prostor);
            Assert.AreEqual("Copati.", model.Pravila.PravilaUporabe);
            pravila.Pridobi = new(IzidPravil.NiNajden, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(pravila).Index(5));
            pravila.Pridobi = new(IzidPravil.Prepovedano, "Tuj.");
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(pravila).Index(5));
        }

        [TestMethod]
        public async Task Test_Kontroler_Shrani()
        {
            var pravila = new LaznaPravila();
            var kontroler = Kontroler(pravila);

            var preusmeritev = (RedirectToActionResult)await kontroler.Shrani(5, Podatki("Novo."));

            Assert.AreEqual("Index", preusmeritev.ActionName);
            Assert.AreEqual(5, preusmeritev.RouteValues!["id"]);
            Assert.AreEqual("Shranjeno.", kontroler.TempData[RacunController.KljucSporocila]);

            pravila.Shrani = new(IzidPravil.Prepovedano, "Tuj.");
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(pravila).Shrani(5, Podatki("Novo.")));
            Assert.AreEqual(2, pravila.Shranjeno);
        }

        [TestMethod]
        public async Task Test_Kontroler_ShraniNeveljavno()
        {
            var pravila = new LaznaPravila();
            var neveljaven = Kontroler(pravila);
            neveljaven.ModelState.AddModelError("Pravila.PravilaUporabe", "Predolgo.");
            var podatki = Podatki("x");

            var view = (ViewResult)await neveljaven.Shrani(5, podatki);

            Assert.AreSame(podatki, ((PravilaViewModel)view.Model!).Pravila);
            Assert.AreEqual(0, pravila.Shranjeno);

            pravila.Pridobi = new(IzidPravil.NiNajden, "Ni.");
            var neobstojec = Kontroler(pravila);
            neobstojec.ModelState.AddModelError("Pravila.PravilaUporabe", "Predolgo.");
            Assert.IsInstanceOfType<NotFoundResult>(await neobstojec.Shrani(5, podatki));
        }

        private static PravilaApiController Api(LaznaPravila pravila) => new(pravila)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        private static void PreveriNapako(IActionResult? rezultat, int status, string naslov)
        {
            var objekt = (ObjectResult)rezultat!;
            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual(naslov, ((ProblemDetails)objekt.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_Pravila()
        {
            var pravila = new LaznaPravila();

            var ok = (OkObjectResult)(await Api(pravila).Pravila(5)).Result!;
            Assert.AreEqual("Copati.", ((PravilaDto)ok.Value!).PravilaUporabe);

            pravila.Javen = false;
            PreveriNapako((await Api(pravila).Pravila(5)).Result, 404, "Prostor ne obstaja.");
        }

        [TestMethod]
        public async Task Test_Api_Shrani()
        {
            var pravila = new LaznaPravila();

            var ok = (OkObjectResult)(await Api(pravila).Shrani(5, Podatki("Novo."))).Result!;
            Assert.AreEqual(5, ((PravilaDto)ok.Value!).ProstorId);

            pravila.Shrani = new(IzidPravil.Prepovedano, "Tuj.");
            PreveriNapako((await Api(pravila).Shrani(5, Podatki("Novo."))).Result, 403, "Tuj.");
            pravila.Shrani = new(IzidPravil.NiNajden, "Ni.");
            PreveriNapako((await Api(pravila).Shrani(5, Podatki("Novo."))).Result, 404, "Ni.");
        }
    }
}
