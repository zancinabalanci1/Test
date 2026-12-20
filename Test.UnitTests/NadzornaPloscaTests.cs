using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Nadzorna plošča upravljalca in izračun zasedenosti (US-23).
    [TestClass]
    public sealed class NadzornaPloscaTests
    {
        // Torek, 15. 12. 2026 ob 20:00; plošča zajema 15.–21. 12.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static NadzornaPloscaService Service(TestnaBaza baza)
        {
            var cas = new FiksniCas(Zdaj);
            return new NadzornaPloscaService(baza.Kontekst, cas, new UpravljanjeRezervacijService(baza.Kontekst, cas));
        }

        private static Rezervacija R(int id, SportniProstor p, DateTime zacetek, int ure, StatusRezervacije status) => new()
        {
            Id = id, SportniProstorId = p.Id, UporabnikId = "ana", Zacetek = zacetek, Konec = zacetek.AddHours(ure), Status = status, Cena = 20m * ure
        };

        private static Placilo Placilo(int rezervacija, decimal znesek, StatusPlacila status, DateTime ustvarjeno) => new()
        {
            RezervacijaId = rezervacija, UporabnikId = "ana", Znesek = znesek, Status = status, Kartica = "Visa •••• 4242", Referenca = "R" + rezervacija, Ustvarjeno = ustvarjeno
        };

        private static void Pripravi(TestnaBaza baza)
        {
            var tabor = baza.Dodaj("Tabor");
            var lent = baza.Dodaj("Lent", aktiven: false);
            var tuj = baza.Dodaj("Tuj");
            tabor.UpravljalecId = lent.UpravljalecId = "marko";
            tuj.UpravljalecId = "luka";
            baza.Kontekst.Users.Add(new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana", Priimek = "Novak" });
            baza.Kontekst.Rezervacije.AddRange(
                R(1, tabor, new DateTime(2026, 12, 16, 10, 0, 0), 2, StatusRezervacije.Potrjena),
                R(2, tabor, new DateTime(2026, 12, 17, 10, 0, 0), 1, StatusRezervacije.NeObdelana),
                R(3, tabor, new DateTime(2026, 12, 25, 10, 0, 0), 1, StatusRezervacije.Potrjena),
                R(4, tabor, new DateTime(2026, 12, 18, 10, 0, 0), 1, StatusRezervacije.Preklicana),
                R(5, tuj, new DateTime(2026, 12, 16, 11, 0, 0), 1, StatusRezervacije.Potrjena));
            baza.Kontekst.BlokadeTerminov.Add(new BlokadaTermina
            {
                SportniProstorId = tabor.Id, Zacetek = new DateTime(2026, 12, 19, 8, 0, 0), Konec = new DateTime(2026, 12, 19, 10, 0, 0), Razlog = "Čiščenje", UstvarilId = "marko"
            });
            baza.Kontekst.Placila.AddRange(
                Placilo(1, 40m, StatusPlacila.Uspesno, new DateTime(2026, 12, 10, 9, 0, 0)),
                Placilo(3, 20m, StatusPlacila.Uspesno, new DateTime(2026, 11, 30, 9, 0, 0)),
                Placilo(2, 20m, StatusPlacila.Zavrnjeno, new DateTime(2026, 12, 10, 9, 0, 0)),
                Placilo(5, 20m, StatusPlacila.Uspesno, new DateTime(2026, 12, 10, 9, 0, 0)));
            baza.Kontekst.SaveChanges();
        }

        // ---------- Zasedenost ----------

        [TestMethod]
        public void Test_Zasedenost()
        {
            var prostor = new SportniProstor { DelovniCasOd = new(16, 0), DelovniCasDo = new(20, 0) };
            var dan = new DateOnly(2026, 12, 17);
            var z = Zasedenost.Izracunaj(prostor, dan, dan.AddDays(1),
                [(new DateTime(2026, 12, 17, 16, 0, 0), new DateTime(2026, 12, 17, 18, 0, 0))],
                [(new DateTime(2026, 12, 18, 19, 0, 0), new DateTime(2026, 12, 18, 20, 0, 0))]);

            Assert.AreEqual(new Zasedenost(8, 2, 1), z);
            Assert.AreEqual(5, z.Prostih);
            Assert.AreEqual(28.6, z.Odstotek);
            Assert.AreEqual(0, Zasedenost.Prazna.Odstotek);
            Assert.AreEqual(new Zasedenost(10, 3, 1), z + new Zasedenost(2, 1, 0));
        }

        // ---------- Nadzorna plošča ----------

        [TestMethod]
        public async Task Test_Plosca_Upravljalec()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var plosca = await Service(baza).PridobiAsync(Marko);

            CollectionAssert.AreEqual(new[] { "Lent", "Tabor" }, plosca.Prostori.Select(p => p.Naziv).ToArray());
            var tabor = plosca.Prostori[1];
            Assert.AreEqual(1, tabor.Cakajocih);
            Assert.AreEqual(2, tabor.Prihajajocih);
            Assert.AreEqual(new Zasedenost(98, 3, 2), tabor.Zasedenost7Dni);
            Assert.AreEqual(3.1, tabor.Zasedenost7Dni.Odstotek);
            Assert.IsFalse(plosca.Prostori[0].Aktiven);
            Assert.AreEqual(new Zasedenost(98, 0, 0), plosca.Prostori[0].Zasedenost7Dni);

            var p = plosca.Povzetek;
            Assert.AreEqual(2, p.Prostorov);
            Assert.AreEqual(1, p.Cakajocih);
            Assert.AreEqual(2, p.Prihajajocih7Dni);
            Assert.AreEqual(new Zasedenost(196, 3, 2), p.Zasedenost7Dni);
            Assert.AreEqual(40m, p.PlacanoTaMesec);
            Assert.AreEqual(1, p.Blokad7Dni);

            CollectionAssert.AreEqual(new[] { 2 }, plosca.Cakajoce.Select(r => r.Id).ToArray());
            CollectionAssert.AreEqual(new[] { 1 }, plosca.Prihajajoce.Select(r => r.Id).ToArray());
            Assert.AreEqual("Ana Novak", plosca.Prihajajoce[0].Uporabnik);
        }

        [TestMethod]
        public async Task Test_Plosca_Administrator()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var plosca = await Service(baza).PridobiAsync(Admin);

            Assert.AreEqual(3, plosca.Povzetek.Prostorov);
            Assert.AreEqual(60m, plosca.Povzetek.PlacanoTaMesec);
            CollectionAssert.AreEqual(new[] { 1, 5 }, plosca.Prihajajoce.Select(r => r.Id).ToArray());
        }

        [TestMethod]
        public async Task Test_Plosca_BrezProstorov()
        {
            using var baza = new TestnaBaza();

            var plosca = await Service(baza).PridobiAsync(Marko);

            Assert.IsEmpty(plosca.Prostori);
            Assert.AreEqual(Zasedenost.Prazna, plosca.Povzetek.Zasedenost7Dni);
            Assert.AreEqual(0m, plosca.Povzetek.PlacanoTaMesec);
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaPlosca : INadzornaPloscaService
        {
            public static readonly NadzornaPlosca Plosca = new(new PovzetekPlosce(0, 0, 0, Zasedenost.Prazna, 0m, 0), [], [], []);
            public Izvajalec? Kdo { get; private set; }

            public Task<NadzornaPlosca> PridobiAsync(Izvajalec kdo)
            {
                Kdo = kdo;
                return Task.FromResult(Plosca);
            }
        }

        private static ControllerContext Kontekst() => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
            }
        };

        [TestMethod]
        public async Task Test_Kontrolerja()
        {
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(NadzornaPloscaController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(NadzornaPloscaApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            var plosca = new LaznaPlosca();

            var view = (ViewResult)await new NadzornaPloscaController(plosca) { ControllerContext = Kontekst() }.Index();
            Assert.AreSame(LaznaPlosca.Plosca, view.Model);
            Assert.AreEqual(new Izvajalec("marko", false), plosca.Kdo);

            var ok = (OkObjectResult)(await new NadzornaPloscaApiController(plosca) { ControllerContext = Kontekst() }.Pridobi()).Result!;
            Assert.AreSame(LaznaPlosca.Plosca, ok.Value);
        }
    }
}
