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
    // Ročni vnos rezervacije s strani upravljalca (US-25).
    [TestClass]
    public sealed class RocniVnosTests
    {
        // Torek, 15. 12. 2026 ob 20:00; termin je v četrtek ob 10:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Termin = new(2026, 12, 17, 10, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static RocniVnosService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, string naziv = "Tabor", string upravljalec = "marko", bool aktiven = true)
        {
            var prostor = baza.Dodaj(naziv, aktiven: aktiven);
            prostor.UpravljalecId = upravljalec;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static RocniVnosPodatki Vnos(SportniProstor prostor, string? stranka = "  ŠD Brezno ", string? email = null, DateTime? zacetek = null, int ure = 2) => new()
        {
            ProstorId = prostor.Id,
            Zacetek = zacetek ?? Termin,
            TrajanjeUr = ure,
            Stranka = stranka,
            Email = email,
            Kontakt = " 041 123 456 ",
            Opomba = " Plačilo ob prihodu. "
        };

        private static void Ana(TestnaBaza baza)
        {
            baza.Kontekst.Users.Add(new ApplicationUser
            {
                Id = "ana", UserName = "ana@demo.si", Email = "ana@demo.si", NormalizedEmail = "ANA@DEMO.SI", Ime = "Ana", Priimek = "Novak"
            });
            baza.Kontekst.SaveChanges();
        }

        // ---------- Servis ----------

        [TestMethod]
        public async Task Test_Prostori()
        {
            using var baza = new TestnaBaza();
            Prostor(baza, "Tabor");
            Prostor(baza, "Lent");
            Prostor(baza, "Tuj", upravljalec: "luka");
            Prostor(baza, "Zaprt", aktiven: false);

            CollectionAssert.AreEqual(new[] { "Lent", "Tabor" }, (await Service(baza).ProstoriAsync(Marko)).Select(p => p.Naziv).ToArray());
            Assert.HasCount(3, await Service(baza).ProstoriAsync(Admin));
        }

        [TestMethod]
        public async Task Test_Vnesi_ZunanjaStranka()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);

            var rezultat = await Service(baza).VnesiAsync(Vnos(tabor), Marko);

            Assert.AreEqual(IzidRocnegaVnosa.Uspeh, rezultat.Izid);
            Assert.AreEqual($"Rezervacija #{rezultat.Rezervacija!.Id} za »Tabor« (ŠD Brezno) je vnesena in potrjena.", rezultat.Sporocilo);
            Assert.AreEqual("ŠD Brezno", rezultat.Stranka);
            var r = baza.Kontekst.Rezervacije.Single();
            Assert.AreEqual(RocniVnosService.ZunanjaStranka, r.UporabnikId);
            Assert.AreEqual(StatusRezervacije.Potrjena, r.Status);
            Assert.IsTrue(r.RocniVnos);
            Assert.AreEqual("ŠD Brezno", r.Stranka);
            Assert.AreEqual("041 123 456", r.StrankaKontakt);
            Assert.AreEqual("Plačilo ob prihodu.", r.Opomba);
            Assert.AreEqual(Termin.AddHours(2), r.Konec);
            Assert.AreEqual(40m, r.Cena);
            Assert.AreEqual(Zdaj, r.Obdelano);
            Assert.AreEqual(0, baza.Kontekst.Obvestila.Count());
            Assert.AreEqual(0, baza.Kontekst.EPostnaSporocila.Count());
        }

        [TestMethod]
        public async Task Test_Vnesi_RegistriranUporabnik()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            Ana(baza);

            var rezultat = await Service(baza).VnesiAsync(Vnos(tabor, stranka: null, email: " Ana@Demo.si "), Admin);

            Assert.AreEqual(IzidRocnegaVnosa.Uspeh, rezultat.Izid);
            StringAssert.EndsWith(rezultat.Sporocilo, "(Ana Novak) je vnesena in potrjena. Uporabnik je prejel potrdilo po e-pošti.");
            var r = baza.Kontekst.Rezervacije.Single();
            Assert.AreEqual("ana", r.UporabnikId);
            Assert.IsNull(r.Stranka);
            Assert.IsNull(r.StrankaKontakt);
            Assert.IsFalse(r.ObvestiloPrebrano);
            Assert.AreEqual(VrstaObvestila.Potrjena, baza.Kontekst.Obvestila.Single().Vrsta);
            StringAssert.StartsWith(baza.Kontekst.EPostnaSporocila.Single().Zadeva, "Potrdilo rezervacije #");
        }

        [TestMethod]
        public async Task Test_Vnesi_NeznanEmailZImenom()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);

            var rezultat = await Service(baza).VnesiAsync(Vnos(tabor, email: "nihce@primer.si"), Marko);

            Assert.AreEqual(RocniVnosService.ZunanjaStranka, rezultat.Rezervacija!.UporabnikId);
            Assert.AreEqual("ŠD Brezno", rezultat.Rezervacija.Stranka);
        }

        [TestMethod]
        public async Task Test_Vnesi_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            var zaprt = Prostor(baza, "Zaprt", aktiven: false);
            var service = Service(baza);

            Assert.AreEqual(IzidRocnegaVnosa.NiNajden, (await service.VnesiAsync(Vnos(zaprt), Admin)).Izid);
            var tuj = await service.VnesiAsync(Vnos(tabor), Luka);
            Assert.AreEqual(IzidRocnegaVnosa.Prepovedano, tuj.Izid);
            Assert.AreEqual(RezultatProstora.Tuj.Sporocilo, tuj.Sporocilo);
            var brezStranke = await service.VnesiAsync(Vnos(tabor, stranka: " ", email: "nihce@primer.si"), Marko);
            Assert.AreEqual(IzidRocnegaVnosa.Neveljavno, brezStranke.Izid);
            Assert.AreEqual(RocniVnosService.ManjkaStranka, brezStranke.Sporocilo);
            Assert.AreEqual(IzidRocnegaVnosa.Neveljavno, (await service.VnesiAsync(Vnos(tabor, stranka: null), Marko)).Izid);
            var preteklost = await service.VnesiAsync(Vnos(tabor, zacetek: Zdaj.AddDays(-1).Date.AddHours(10)), Marko);
            Assert.AreEqual(IzidRocnegaVnosa.Neveljavno, preteklost.Izid);
            StringAssert.Contains(preteklost.Sporocilo, "preteklosti");
            Assert.AreEqual(IzidRocnegaVnosa.Neveljavno, (await service.VnesiAsync(Vnos(tabor, ure: 5), Marko)).Izid);
            Assert.AreEqual(0, baza.Kontekst.Rezervacije.Count());
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.VnesiAsync(null!, Marko));
        }

        [TestMethod]
        public async Task Test_Vnesi_ZasedenTermin()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            var service = Service(baza);
            await service.VnesiAsync(Vnos(tabor), Marko);

            var zaseden = await service.VnesiAsync(Vnos(tabor, zacetek: Termin.AddHours(1)), Marko);

            Assert.AreEqual(IzidRocnegaVnosa.Zaseden, zaseden.Izid);
            Assert.AreEqual(RezervacijaService.ZasedenTermin, zaseden.Sporocilo);
            // Preklicana rezervacija termina ne zaseda.
            baza.Kontekst.Rezervacije.Single().Status = StatusRezervacije.Preklicana;
            baza.Kontekst.SaveChanges();
            Assert.AreEqual(IzidRocnegaVnosa.Uspeh, (await service.VnesiAsync(Vnos(tabor, zacetek: Termin.AddHours(1)), Marko)).Izid);
        }

        [TestMethod]
        public async Task Test_Vnesi_BlokiranTermin()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            baza.Kontekst.BlokadeTerminov.Add(new BlokadaTermina
            {
                SportniProstorId = tabor.Id, Zacetek = Termin, Konec = Termin.AddHours(4), Razlog = "Turnir", UstvarilId = "marko"
            });
            baza.Kontekst.SaveChanges();

            var rezultat = await Service(baza).VnesiAsync(Vnos(tabor), Marko);

            Assert.AreEqual(IzidRocnegaVnosa.Zaseden, rezultat.Izid);
            Assert.AreEqual(RezervacijaService.BlokiranTermin("Turnir"), rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_UpravljalecVidiZunanjoStranko()
        {
            using var baza = new TestnaBaza();
            var tabor = Prostor(baza);
            await Service(baza).VnesiAsync(Vnos(tabor), Marko);
            baza.Kontekst.Rezervacije.Add(new Rezervacija { SportniProstorId = tabor.Id, UporabnikId = "izbrisan", Zacetek = Termin.AddDays(1), Konec = Termin.AddDays(1).AddHours(1) });
            baza.Kontekst.SaveChanges();

            var seznam = await new UpravljanjeRezervacijService(baza.Kontekst, new FiksniCas(Zdaj)).PrihajajoceAsync(Marko, samoCakajoce: false);

            Assert.AreEqual("ŠD Brezno", seznam[0].Uporabnik);
            Assert.AreEqual("041 123 456", seznam[0].Email);
            Assert.AreEqual("Neznan uporabnik", seznam[1].Uporabnik);
            Assert.AreEqual(string.Empty, seznam[1].Email);
        }

        // ---------- Kontrolerja ----------

        private sealed class LazniVnos : IRocniVnosService
        {
            public static readonly SportniProstor Tabor = new() { Id = 3, Naziv = "Tabor" };
            public RezultatRocnegaVnosa Rezultat { get; set; } = new(IzidRocnegaVnosa.Uspeh, "Vneseno.",
                new Rezervacija { Id = 9, SportniProstorId = 3, SportniProstor = Tabor, UporabnikId = RocniVnosService.ZunanjaStranka, Zacetek = Termin, Konec = Termin.AddHours(1), Status = StatusRezervacije.Potrjena, Cena = 35m, StrankaKontakt = "041" }, "ŠD Brezno");
            public int Vneseno { get; private set; }

            public Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo) => Task.FromResult<IReadOnlyList<SportniProstor>>([Tabor]);

            public Task<RezultatRocnegaVnosa> VnesiAsync(RocniVnosPodatki podatki, Izvajalec kdo)
            {
                Vneseno++;
                return Task.FromResult(Rezultat);
            }
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
        };

        private static RocniVnosController Kontroler(LazniVnos vnos)
        {
            var http = Http();
            return new RocniVnosController(vnos)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator", typeof(RocniVnosController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            Assert.AreEqual("Upravljalec,Administrator", typeof(RocniVnosApiController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var view = (ViewResult)await Kontroler(new LazniVnos()).Index(3);

            var model = (RocniVnosViewModel)view.Model!;
            Assert.AreEqual("Index", view.ViewName);
            Assert.AreEqual(3, model.Vnos.ProstorId);
            Assert.HasCount(1, model.Prostori);
            Assert.IsEmpty(new RocniVnosViewModel().Prostori);
        }

        [TestMethod]
        public async Task Test_Kontroler_Vnesi()
        {
            var vnos = new LazniVnos();
            var kontroler = Kontroler(vnos);

            var preusmeritev = (RedirectToActionResult)await kontroler.Vnesi(new RocniVnosPodatki());

            Assert.AreEqual("Index", preusmeritev.ActionName);
            Assert.AreEqual("UpravljanjeRezervacij", preusmeritev.ControllerName);
            Assert.AreEqual(true, preusmeritev.RouteValues!["vse"]);
            Assert.AreEqual("Vneseno.", kontroler.TempData[RacunController.KljucSporocila]);

            vnos.Rezultat = new(IzidRocnegaVnosa.Prepovedano, "Tuj.");
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(vnos).Vnesi(new RocniVnosPodatki()));

            vnos.Rezultat = new(IzidRocnegaVnosa.Zaseden, "Zaseden.");
            var zaseden = Kontroler(vnos);
            var view = (ViewResult)await zaseden.Vnesi(new RocniVnosPodatki { Stranka = "X" });
            Assert.AreEqual("Zaseden.", zaseden.ModelState[string.Empty]!.Errors.Single().ErrorMessage);
            Assert.AreEqual("X", ((RocniVnosViewModel)view.Model!).Vnos.Stranka);

            var neveljaven = Kontroler(vnos);
            neveljaven.ModelState.AddModelError("Vnos.ProstorId", "Izberite športni prostor.");
            Assert.IsInstanceOfType<ViewResult>(await neveljaven.Vnesi(new RocniVnosPodatki()));
            Assert.AreEqual(3, vnos.Vneseno);
        }

        private static RocniVnosApiController Api(LazniVnos vnos) => new(vnos)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        [TestMethod]
        public async Task Test_Api_Vnesi()
        {
            var vnos = new LazniVnos();

            var created = (CreatedResult)(await Api(vnos).Vnesi(new RocniVnosPodatki())).Result!;
            Assert.AreEqual("/api/rezervacije/9", created.Location);
            var dto = (RocnaRezervacijaDto)created.Value!;
            Assert.AreEqual("ŠD Brezno", dto.Stranka);
            Assert.AreEqual("Tabor", dto.Prostor);
            Assert.IsFalse(dto.Registriran);

            vnos.Rezultat.Rezervacija!.UporabnikId = "ana";
            Assert.IsTrue(((RocnaRezervacijaDto)((CreatedResult)(await Api(vnos).Vnesi(new RocniVnosPodatki())).Result!).Value!).Registriran);

            foreach (var (izid, status) in new[] { (IzidRocnegaVnosa.NiNajden, 404), (IzidRocnegaVnosa.Prepovedano, 403), (IzidRocnegaVnosa.Zaseden, 409), (IzidRocnegaVnosa.Neveljavno, 400) })
            {
                vnos.Rezultat = new(izid, "Napaka.");
                var napaka = (ObjectResult)(await Api(vnos).Vnesi(new RocniVnosPodatki())).Result!;
                Assert.AreEqual(status, napaka.StatusCode);
                Assert.AreEqual("Napaka.", ((ProblemDetails)napaka.Value!).Title);
            }
        }
    }
}
