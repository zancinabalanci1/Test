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
    // Ocenjevanje prostorov (US-34).
    [TestClass]
    public sealed class OceneTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);

        private static OceneService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static void Uporabnik(TestnaBaza baza, string id, string ime, string priimek)
        {
            baza.Kontekst.Users.Add(new ApplicationUser { Id = id, UserName = id, Email = id + "@demo.si", Ime = ime, Priimek = priimek });
            baza.Kontekst.SaveChanges();
        }

        private static void Rezervacija(TestnaBaza baza, SportniProstor prostor, string uporabnik, DateTime zacetek, StatusRezervacije status = StatusRezervacije.Potrjena)
        {
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = uporabnik,
                Zacetek = zacetek,
                Konec = zacetek.AddHours(1),
                Status = status
            });
            baza.Kontekst.SaveChanges();
        }

        private static void DodajOceno(TestnaBaza baza, SportniProstor prostor, string uporabnik, int vrednost, DateTime oddano, string? mnenje = null)
        {
            baza.Kontekst.Ocene.Add(new Ocena { SportniProstorId = prostor.Id, UporabnikId = uporabnik, Vrednost = vrednost, Oddano = oddano, Mnenje = mnenje });
            baza.Kontekst.SaveChanges();
        }

        private static OcenaPodatki Podatki(int vrednost, string? mnenje = null) => new() { Vrednost = vrednost, Mnenje = mnenje };

        // ---------- Pomožne funkcije ----------

        [TestMethod]
        public void Test_AvtorInPovzetek()
        {
            Assert.AreEqual("Ana N.", OceneService.Avtor("Ana", "Novak"));
            Assert.AreEqual("Ana", OceneService.Avtor("Ana", " "));
            Assert.AreEqual("Uporabnik", OceneService.Avtor(null, "Novak"));
            Assert.AreEqual("4,5", new PovzetekOcen(4.5, 2).PovprecjeOpis);
            Assert.AreEqual(new PovzetekOcen(0, 0), PovzetekOcen.Prazen);
        }

        [TestMethod]
        public void Test_ZaApi()
        {
            var prikaz = new OcenaPrikaz(1, "Ana N.", 5, "Super", Zdaj, true);
            var ocene = new OceneProstora(3, new PovzetekOcen(5, 1), [prikaz], true, prikaz);

            Assert.AreEqual(new OceneProstoraDto(3, 5, 1, ocene.Ocene), ocene.ZaApi());
        }

        // ---------- Servis ----------

        [TestMethod]
        public async Task Test_Povzetki()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var tezno = baza.Dodaj("Tezno");
            var tabor = baza.Dodaj("Tabor");
            DodajOceno(baza, lent, "ana", 4, Zdaj);
            DodajOceno(baza, lent, "luka", 5, Zdaj);
            DodajOceno(baza, lent, "peter", 5, Zdaj);
            DodajOceno(baza, tezno, "ana", 2, Zdaj);

            var povzetki = await Service(baza).PovzetkiAsync([lent.Id, tezno.Id, tabor.Id]);

            Assert.AreEqual(new PovzetekOcen(4.7, 3), povzetki[lent.Id]);
            Assert.AreEqual(new PovzetekOcen(2, 1), povzetki[tezno.Id]);
            Assert.IsFalse(povzetki.ContainsKey(tabor.Id));
        }

        [TestMethod]
        public async Task Test_ZaProstor()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            Uporabnik(baza, "ana", "Ana", "Novak");
            DodajOceno(baza, lent, "ana", 4, Zdaj.AddDays(-2), "Lepo.");
            DodajOceno(baza, lent, "izbrisan", 5, Zdaj.AddDays(-1));
            Rezervacija(baza, lent, "ana", Zdaj.AddDays(-3));

            var zaAno = await Service(baza).ZaProstorAsync(lent.Id, "ana");
            var anonimno = await Service(baza).ZaProstorAsync(lent.Id, null);

            Assert.AreEqual(new PovzetekOcen(4.5, 2), zaAno!.Povzetek);
            CollectionAssert.AreEqual(new[] { "Uporabnik", "Ana N." }, zaAno.Ocene.Select(o => o.Avtor).ToArray());
            Assert.IsTrue(zaAno.LahkoOceni);
            Assert.AreEqual("Lepo.", zaAno.Moja!.Mnenje);
            Assert.IsTrue(zaAno.Moja.JeMoja);
            Assert.IsFalse(anonimno!.LahkoOceni);
            Assert.IsNull(anonimno.Moja);
            Assert.IsFalse(anonimno.Ocene.Any(o => o.JeMoja));
        }

        [TestMethod]
        public async Task Test_ZaProstor_BrezOcenInNeobstojec()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var zaprt = baza.Dodaj("Zaprt", aktiven: false);

            var prazne = await Service(baza).ZaProstorAsync(lent.Id, "ana");

            Assert.AreEqual(PovzetekOcen.Prazen, prazne!.Povzetek);
            Assert.IsEmpty(prazne.Ocene);
            Assert.IsFalse(prazne.LahkoOceni);
            Assert.IsNull(await Service(baza).ZaProstorAsync(zaprt.Id, "ana"));
            Assert.IsNull(await Service(baza).ZaProstorAsync(999, "ana"));
        }

        [TestMethod]
        public async Task Test_Oddaj_InPosodobi()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            Rezervacija(baza, lent, "ana", Zdaj.AddHours(-1));

            var prva = await Service(baza).OddajAsync(lent.Id, "ana", Podatki(4, "  Odlična dvorana.  "));
            var druga = await Service(baza).OddajAsync(lent.Id, "ana", Podatki(5, "   "));

            Assert.AreEqual(IzidOcene.Oddana, prva.Izid);
            Assert.AreEqual("Hvala! Vaša ocena (4/5) za »Lent« je shranjena.", prva.Sporocilo);
            Assert.AreEqual(IzidOcene.Posodobljena, druga.Izid);
            Assert.AreEqual("Vaša ocena za »Lent« je posodobljena (5/5).", druga.Sporocilo);
            var ocena = baza.Kontekst.Ocene.Single();
            Assert.AreEqual(5, ocena.Vrednost);
            Assert.IsNull(ocena.Mnenje);
            Assert.AreEqual(Zdaj, ocena.Oddano);
            Assert.AreEqual(prva.Ocena!.Id, druga.Ocena!.Id);
        }

        [TestMethod]
        public async Task Test_Oddaj_MnenjeSeShraniObrezano()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            Rezervacija(baza, lent, "ana", Zdaj.AddDays(-1));

            await Service(baza).OddajAsync(lent.Id, "ana", Podatki(3, "  Garderobe so majhne.  "));

            Assert.AreEqual("Garderobe so majhne.", baza.Kontekst.Ocene.Single().Mnenje);
        }

        [TestMethod]
        public async Task Test_Oddaj_SamoPoUporabi()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var tezno = baza.Dodaj("Tezno");
            var zaprt = baza.Dodaj("Zaprt", aktiven: false);
            // Ne štejejo: prihodnja, preklicana, neobdelana in rezervacija drugega prostora ali uporabnika.
            Rezervacija(baza, lent, "ana", Zdaj.AddHours(1));
            Rezervacija(baza, lent, "ana", Zdaj.AddDays(-1), StatusRezervacije.Preklicana);
            Rezervacija(baza, lent, "ana", Zdaj.AddDays(-1), StatusRezervacije.NeObdelana);
            Rezervacija(baza, tezno, "ana", Zdaj.AddDays(-1));
            Rezervacija(baza, lent, "luka", Zdaj.AddDays(-1));
            // Rezervacija, ki še traja, tudi ne šteje.
            Rezervacija(baza, lent, "ana", Zdaj.AddMinutes(-30));
            var service = Service(baza);

            var rezultat = await service.OddajAsync(lent.Id, "ana", Podatki(5));

            Assert.AreEqual(IzidOcene.NiUpravicen, rezultat.Izid);
            Assert.AreEqual(OceneService.NiUporabe, rezultat.Sporocilo);
            Assert.AreEqual(IzidOcene.NiNajden, (await service.OddajAsync(zaprt.Id, "ana", Podatki(5))).Izid);
            Assert.AreEqual(OceneService.NeobstojecProstor, (await service.OddajAsync(999, "ana", Podatki(5))).Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.Ocene.Count());
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.OddajAsync(lent.Id, "ana", null!));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.OddajAsync(lent.Id, " ", Podatki(5)));
        }

        [TestMethod]
        public async Task Test_Izbrisi()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            DodajOceno(baza, lent, "ana", 4, Zdaj);
            DodajOceno(baza, lent, "luka", 2, Zdaj);

            Assert.IsTrue(await Service(baza).IzbrisiAsync(lent.Id, "ana"));
            Assert.IsFalse(await Service(baza).IzbrisiAsync(lent.Id, "ana"));
            Assert.AreEqual("luka", baza.Kontekst.Ocene.Single().UporabnikId);
        }

        [TestMethod]
        public async Task Test_OceneSeIzbrisejoSProstorom()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            DodajOceno(baza, lent, "ana", 4, Zdaj);

            baza.Kontekst.SportniProstori.Remove(lent);
            await baza.Kontekst.SaveChangesAsync();

            Assert.AreEqual(0, baza.Kontekst.Ocene.Count());
        }

        // ---------- Kontrolerja ----------

        private sealed class LazneOcene : IOceneService
        {
            public RezultatOcene Rezultat { get; set; } = new(IzidOcene.Oddana, "Hvala!", new Ocena { Id = 7, Vrednost = 5, Mnenje = "Super", Oddano = Zdaj });
            public bool Izbrisano { get; set; } = true;
            public OceneProstora? Ocene { get; set; } = new(3, new PovzetekOcen(5, 1), [], false, null);
            public string? Uporabnik { get; private set; }

            public Task<IReadOnlyDictionary<int, PovzetekOcen>> PovzetkiAsync(IReadOnlyCollection<int> prostorIdji) =>
                Task.FromResult<IReadOnlyDictionary<int, PovzetekOcen>>(new Dictionary<int, PovzetekOcen>());

            public Task<OceneProstora?> ZaProstorAsync(int prostorId, string? uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Ocene);
            }

            public Task<RezultatOcene> OddajAsync(int prostorId, string uporabnikId, OcenaPodatki podatki)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Rezultat);
            }

            public Task<bool> IzbrisiAsync(int prostorId, string uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Izbrisano);
            }
        }

        private static HttpContext Http(string? id = "ana") => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(id is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
        };

        private static OceneController Kontroler(LazneOcene ocene, string? id = "ana")
        {
            var http = Http(id);
            return new OceneController(ocene)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_Avtorizacija()
        {
            Assert.IsNotNull(typeof(OceneController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(OceneApiController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(OceneApiController).GetMethod(nameof(OceneApiController.Seznam))!.GetCustomAttribute<AllowAnonymousAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_Oddaj()
        {
            var ocene = new LazneOcene();
            var kontroler = Kontroler(ocene);

            var preusmeritev = (RedirectToActionResult)await kontroler.Oddaj(3, Podatki(5));

            Assert.AreEqual("Podrobnosti", preusmeritev.ActionName);
            Assert.AreEqual("Prostori", preusmeritev.ControllerName);
            Assert.AreEqual("ocene", preusmeritev.Fragment);
            Assert.AreEqual(3, preusmeritev.RouteValues!["id"]);
            Assert.AreEqual("Hvala!", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual("ana", ocene.Uporabnik);
        }

        [TestMethod]
        public async Task Test_Kontroler_OddajNeuspesno()
        {
            var ocene = new LazneOcene { Rezultat = new(IzidOcene.NiUpravicen, OceneService.NiUporabe) };
            var kontroler = Kontroler(ocene, null);
            Assert.IsInstanceOfType<RedirectToActionResult>(await kontroler.Oddaj(3, Podatki(5)));
            Assert.AreEqual(OceneService.NiUporabe, kontroler.TempData[RezervacijeController.KljucNapake]);
            Assert.AreEqual(string.Empty, ocene.Uporabnik);

            ocene.Rezultat = new(IzidOcene.NiNajden, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(ocene).Oddaj(3, Podatki(5)));

            var neveljaven = Kontroler(ocene);
            neveljaven.ModelState.AddModelError("Vrednost", "Ocena mora biti od 1 do 5.");
            Assert.IsInstanceOfType<RedirectToActionResult>(await neveljaven.Oddaj(3, Podatki(9)));
            Assert.AreEqual("Ocena mora biti od 1 do 5.", neveljaven.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Kontroler_Izbrisi()
        {
            var ocene = new LazneOcene();
            var kontroler = Kontroler(ocene);

            Assert.IsInstanceOfType<RedirectToActionResult>(await kontroler.Izbrisi(3));
            Assert.AreEqual("Vaša ocena je izbrisana.", kontroler.TempData[RacunController.KljucSporocila]);

            ocene.Izbrisano = false;
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(ocene).Izbrisi(3));
        }

        private static OceneApiController Api(LazneOcene ocene, string? id = "ana") => new(ocene)
        {
            ControllerContext = new ControllerContext { HttpContext = Http(id) }
        };

        private static void PreveriNapako(IActionResult? rezultat, int status, string naslov)
        {
            var objekt = (ObjectResult)rezultat!;
            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual(naslov, ((ProblemDetails)objekt.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_Seznam()
        {
            var ocene = new LazneOcene();

            var ok = (OkObjectResult)(await Api(ocene, null).Seznam(3)).Result!;
            Assert.AreEqual(5, ((OceneProstoraDto)ok.Value!).Povprecje);
            Assert.IsNull(ocene.Uporabnik);

            ocene.Ocene = null;
            PreveriNapako((await Api(ocene).Seznam(3)).Result, 404, OceneService.NeobstojecProstor);
        }

        [TestMethod]
        public async Task Test_Api_Oddaj()
        {
            var ocene = new LazneOcene();

            var created = (CreatedResult)(await Api(ocene).Oddaj(3, Podatki(5))).Result!;
            Assert.AreEqual("/api/prostori/3/ocene/moja", created.Location);
            Assert.AreEqual(new OcenaPrikaz(7, "Vi", 5, "Super", Zdaj, true), created.Value);

            ocene.Rezultat = ocene.Rezultat with { Izid = IzidOcene.Posodobljena };
            Assert.IsInstanceOfType<OkObjectResult>((await Api(ocene).Oddaj(3, Podatki(5))).Result);

            ocene.Rezultat = new(IzidOcene.NiNajden, "Ni.");
            PreveriNapako((await Api(ocene).Oddaj(3, Podatki(5))).Result, 404, "Ni.");

            ocene.Rezultat = new(IzidOcene.NiUpravicen, OceneService.NiUporabe);
            PreveriNapako((await Api(ocene).Oddaj(3, Podatki(5))).Result, 400, OceneService.NiUporabe);
        }

        [TestMethod]
        public async Task Test_Api_Izbrisi()
        {
            var ocene = new LazneOcene();
            Assert.IsInstanceOfType<NoContentResult>(await Api(ocene).Izbrisi(3));

            ocene.Izbrisano = false;
            PreveriNapako(await Api(ocene).Izbrisi(3), 404, "Tega prostora še niste ocenili.");
        }
    }
}
