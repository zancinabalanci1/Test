using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Lažna verifikacija za teste kontrolerjev (US-05).
    internal sealed class LaznaVerifikacija : IVerifikacijaService
    {
        public RezultatVerifikacije Poslji { get; set; } = new(IzidVerifikacije.Poslano, "Povezavo smo poslali.", "ana@primer.si");
        public RezultatVerifikacije Potrdi { get; set; } = new(IzidVerifikacije.Potrjeno, "Potrjeno.", "ana@primer.si");
        public string? Uporabnik { get; private set; }
        public string? Osnova { get; private set; }

        public Task<RezultatVerifikacije> PosljiAsync(string uporabnikId, string osnova)
        {
            Uporabnik = uporabnikId;
            Osnova = osnova;
            return Task.FromResult(Poslji);
        }

        public Task<RezultatVerifikacije> PotrdiAsync(string? uporabnikId, string? zeton) => Task.FromResult(Potrdi);

        public Task<bool> JePotrjenAsync(string uporabnikId) => Task.FromResult(true);
    }

    // Potrditev e-poštnega naslova (US-05).
    [TestClass]
    public sealed class VerifikacijaTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);

        private static VerifikacijaService Service(TestnaBaza baza, DateTime? cas = null) => new(baza.Kontekst, new FiksniCas(cas ?? Zdaj));

        private static ApplicationUser Uporabnik(TestnaBaza baza, string id = "ana", bool potrjen = false)
        {
            var uporabnik = new ApplicationUser { Id = id, UserName = id + "@primer.si", Email = id + "@primer.si", Ime = "Ana", EmailConfirmed = potrjen };
            baza.Kontekst.Users.Add(uporabnik);
            baza.Kontekst.SaveChanges();
            return uporabnik;
        }

        // Žeton iz povezave v zadnjem poslanem sporočilu.
        private static string Zeton(TestnaBaza baza) =>
            baza.Kontekst.EPostnaSporocila.OrderByDescending(e => e.Id).First().Besedilo.Split("zeton=")[1].Split('\n')[0];

        // ---------- Pomožne funkcije ----------

        [TestMethod]
        public void Test_ZetonInZgostitev()
        {
            var a = VerifikacijaService.NovZeton();

            Assert.AreEqual(64, a.Length);
            Assert.AreNotEqual(a, VerifikacijaService.NovZeton());
            Assert.AreEqual(64, VerifikacijaService.Zgostitev(a).Length);
            Assert.AreEqual(VerifikacijaService.Zgostitev(a), VerifikacijaService.Zgostitev(a));
            Assert.AreNotEqual(a, VerifikacijaService.Zgostitev(a));
        }

        [TestMethod]
        public void Test_BesediloInOsnova()
        {
            StringAssert.StartsWith(VerifikacijaService.Besedilo("Ana", "https://x/p"), "Pozdravljeni, Ana,\n\nhvala za registracijo");
            StringAssert.Contains(VerifikacijaService.Besedilo("", "https://x/p"), "\n\nhttps://x/p\n\nPovezava velja 24 ur");
            StringAssert.StartsWith(VerifikacijaService.Besedilo(" ", "p"), "Pozdravljeni,\n");

            var http = new DefaultHttpContext();
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("localhost", 5001);
            http.Request.PathBase = "/app";
            Assert.AreEqual("https://localhost:5001/app", VerifikacijaService.Osnova(http.Request));
        }

        // ---------- Pošiljanje ----------

        [TestMethod]
        public async Task Test_Poslji()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);

            var rezultat = await Service(baza).PosljiAsync("ana", "https://localhost:5001/");

            Assert.AreEqual(IzidVerifikacije.Poslano, rezultat.Izid);
            Assert.AreEqual("Povezavo za potrditev e-poštnega naslova smo poslali na ana@primer.si.", rezultat.Sporocilo);
            var sporocilo = baza.Kontekst.EPostnaSporocila.Single();
            Assert.AreEqual(VerifikacijaService.Zadeva, sporocilo.Zadeva);
            Assert.AreEqual("ana@primer.si", sporocilo.Prejemnik);
            Assert.IsNull(sporocilo.RezervacijaId);
            StringAssert.Contains(sporocilo.Besedilo, "https://localhost:5001/Verifikacija/Potrdi?uporabnik=ana&zeton=");
            var uporabnik = baza.Kontekst.Users.Single();
            Assert.AreEqual(VerifikacijaService.Zgostitev(Zeton(baza)), uporabnik.VerifikacijaZeton);
            Assert.AreEqual(Zdaj.AddHours(24), uporabnik.VerifikacijaVelja);
        }

        [TestMethod]
        public async Task Test_Poslji_ZePotrjenInNeobstojec()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza, potrjen: true);

            var potrjen = await Service(baza).PosljiAsync("ana", "x");

            Assert.AreEqual(IzidVerifikacije.ZePotrjen, potrjen.Izid);
            Assert.AreEqual("Vaš e-poštni naslov ana@primer.si je že potrjen.", potrjen.Sporocilo);
            Assert.AreEqual(IzidVerifikacije.NiNajden, (await Service(baza).PosljiAsync("nihce", "x")).Izid);
            Assert.AreEqual(0, baza.Kontekst.EPostnaSporocila.Count());
        }

        // ---------- Potrditev ----------

        [TestMethod]
        public async Task Test_Potrdi()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            await Service(baza).PosljiAsync("ana", "x");
            var zeton = Zeton(baza);

            var rezultat = await Service(baza, Zdaj.AddHours(23)).PotrdiAsync("ana", zeton);

            Assert.AreEqual(IzidVerifikacije.Potrjeno, rezultat.Izid);
            Assert.AreEqual("Hvala! Vaš e-poštni naslov ana@primer.si je potrjen.", rezultat.Sporocilo);
            var uporabnik = baza.Kontekst.Users.Single();
            Assert.IsTrue(uporabnik.EmailConfirmed);
            Assert.AreEqual(Zdaj.AddHours(23), uporabnik.EPostaPotrjena);
            Assert.IsNull(uporabnik.VerifikacijaZeton);
            Assert.IsNull(uporabnik.VerifikacijaVelja);
            Assert.IsTrue(await Service(baza).JePotrjenAsync("ana"));

            // Ponovna uporaba iste povezave
            var ponovno = await Service(baza).PotrdiAsync("ana", zeton);
            Assert.AreEqual(IzidVerifikacije.ZeUporabljena, ponovno.Izid);
            Assert.AreEqual(VerifikacijaService.ZeUporabljena, ponovno.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Potrdi_Neveljavna()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            var service = Service(baza);

            Assert.AreEqual(IzidVerifikacije.Neveljavna, (await service.PotrdiAsync("ana", "abc")).Izid);
            await service.PosljiAsync("ana", "x");
            var stari = Zeton(baza);
            await service.PosljiAsync("ana", "x");

            var rezultat = await service.PotrdiAsync("ana", stari);

            Assert.AreEqual(IzidVerifikacije.Neveljavna, rezultat.Izid);
            Assert.AreEqual(VerifikacijaService.NeveljavnaPovezava, rezultat.Sporocilo);
            Assert.AreEqual(IzidVerifikacije.Neveljavna, (await service.PotrdiAsync("nihce", Zeton(baza))).Izid);
            Assert.AreEqual(IzidVerifikacije.Neveljavna, (await service.PotrdiAsync(null, "abc")).Izid);
            Assert.AreEqual(IzidVerifikacije.Neveljavna, (await service.PotrdiAsync("ana", " ")).Izid);
            Assert.IsFalse(await service.JePotrjenAsync("ana"));
        }

        [TestMethod]
        public async Task Test_Potrdi_Potekla()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            await Service(baza).PosljiAsync("ana", "x");

            var rezultat = await Service(baza, Zdaj.AddHours(25)).PotrdiAsync("ana", Zeton(baza));

            Assert.AreEqual(IzidVerifikacije.Potekla, rezultat.Izid);
            Assert.AreEqual(VerifikacijaService.Potekla, rezultat.Sporocilo);
            Assert.IsFalse(baza.Kontekst.Users.Single().EmailConfirmed);
        }

        [TestMethod]
        public async Task Test_ProfilVsebujeStatus()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza, potrjen: true);
            var service = new UporabnikiService(TestnaIdentiteta.UserManager(baza));

            Assert.IsTrue((await service.PridobiProfilAsync("ana"))!.EPostaPotrjena);
        }

        // ---------- Kontrolerja ----------

        private static HttpContext Http(string? id = "ana") => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(id is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
        };

        private static VerifikacijaController Kontroler(LaznaVerifikacija verifikacija)
        {
            var http = Http();
            http.Request.Scheme = "https";
            http.Request.Host = new HostString("primer.si");
            return new VerifikacijaController(verifikacija)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_Dostop()
        {
            Assert.IsNotNull(typeof(VerifikacijaController).GetMethod(nameof(VerifikacijaController.Potrdi))!.GetCustomAttribute<AllowAnonymousAttribute>());
            Assert.IsNotNull(typeof(VerifikacijaController).GetMethod(nameof(VerifikacijaController.PosljiZnova))!.GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(VerifikacijaApiController).GetMethod(nameof(VerifikacijaApiController.PosljiZnova))!.GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(VerifikacijaApiController).GetMethod(nameof(VerifikacijaApiController.Potrdi))!.GetCustomAttribute<AllowAnonymousAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_Potrdi()
        {
            var view = (ViewResult)await Kontroler(new LaznaVerifikacija()).Potrdi("ana", "z");

            Assert.AreEqual(IzidVerifikacije.Potrjeno, ((RezultatVerifikacije)view.Model!).Izid);
        }

        [TestMethod]
        public async Task Test_Kontroler_PosljiZnova()
        {
            var verifikacija = new LaznaVerifikacija();
            var kontroler = Kontroler(verifikacija);

            var preusmeritev = (RedirectToActionResult)await kontroler.PosljiZnova();

            Assert.AreEqual("Profil", preusmeritev.ActionName);
            Assert.AreEqual("Racun", preusmeritev.ControllerName);
            Assert.AreEqual("Povezavo smo poslali. Odprite jo v nabiralniku »E-pošta«.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual("ana", verifikacija.Uporabnik);
            Assert.AreEqual("https://primer.si", verifikacija.Osnova);

            verifikacija.Poslji = new(IzidVerifikacije.ZePotrjen, "Že potrjen.");
            var potrjen = Kontroler(verifikacija);
            await potrjen.PosljiZnova();
            Assert.AreEqual("Že potrjen.", potrjen.TempData[RacunController.KljucSporocila]);
        }

        private sealed class LazniUporabniki : IUporabnikiService
        {
            public RezultatRegistracije Registracija { get; set; } =
                new(IdentityResult.Success, new ApplicationUser { Id = "nov", Email = "nov@primer.si", Ime = "Nina", Priimek = "Kos" });

            public Task<RezultatRegistracije> RegistrirajAsync(RegistracijaViewModel podatki) => Task.FromResult(Registracija);

            public Task<ProfilViewModel?> PridobiProfilAsync(string uporabnikId) => throw new NotSupportedException();

            public Task<IdentityResult?> PosodobiProfilAsync(string uporabnikId, ProfilViewModel podatki) => throw new NotSupportedException();

            public Task<bool> JeDeaktiviranAsync(string email) => throw new NotSupportedException();
        }

        private static VerifikacijaApiController Api(LazniUporabniki uporabniki, LaznaVerifikacija verifikacija) =>
            new(uporabniki, verifikacija) { ControllerContext = new ControllerContext { HttpContext = Http() } };

        private static void PreveriNapako(IActionResult? rezultat, int status, string naslov)
        {
            var objekt = (ObjectResult)rezultat!;
            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual(naslov, ((ProblemDetails)objekt.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_Registracija()
        {
            var uporabniki = new LazniUporabniki();
            var verifikacija = new LaznaVerifikacija();

            var created = (CreatedResult)(await Api(uporabniki, verifikacija).Registracija(new RegistracijaViewModel())).Result!;

            Assert.AreEqual("/api/racun/jaz", created.Location);
            Assert.AreEqual(new RegistracijaApiOdgovor("nov@primer.si", "Nina", "Kos", false, "Registracija je uspela. Povezavo smo poslali."), created.Value);
            Assert.AreEqual("nov", verifikacija.Uporabnik);

            uporabniki.Registracija = new(IdentityResult.Failed(
                new IdentityError { Description = "Naslov je že v uporabi." }, new IdentityError { Description = "Geslo je prekratko." }), null);
            PreveriNapako((await Api(uporabniki, verifikacija).Registracija(new RegistracijaViewModel())).Result, 400,
                "Naslov je že v uporabi. Geslo je prekratko.");
        }

        [TestMethod]
        public async Task Test_Api_Potrdi()
        {
            var verifikacija = new LaznaVerifikacija();
            var zahteva = new PotrditevEPosteZahteva { UporabnikId = "ana", Zeton = "z" };

            var ok = (OkObjectResult)(await Api(new(), verifikacija).Potrdi(zahteva)).Result!;
            Assert.AreEqual(new VerifikacijaOdgovor("Potrjeno.", "ana@primer.si"), ok.Value);

            verifikacija.Potrdi = new(IzidVerifikacije.ZeUporabljena, "Že.");
            PreveriNapako((await Api(new(), verifikacija).Potrdi(zahteva)).Result, 409, "Že.");
            verifikacija.Potrdi = new(IzidVerifikacije.Potekla, "Potekla.");
            PreveriNapako((await Api(new(), verifikacija).Potrdi(zahteva)).Result, 400, "Potekla.");
        }

        [TestMethod]
        public async Task Test_Api_PosljiZnova()
        {
            var verifikacija = new LaznaVerifikacija();

            Assert.IsInstanceOfType<OkObjectResult>((await Api(new(), verifikacija).PosljiZnova()).Result);
            verifikacija.Poslji = new(IzidVerifikacije.ZePotrjen, "Že potrjen.");
            PreveriNapako((await Api(new(), verifikacija).PosljiZnova()).Result, 409, "Že potrjen.");
            verifikacija.Poslji = new(IzidVerifikacije.NiNajden, "Ni.");
            PreveriNapako((await Api(new(), verifikacija).PosljiZnova()).Result, 404, "Ni.");
        }
    }
}
