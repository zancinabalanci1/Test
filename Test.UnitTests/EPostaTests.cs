using System.Reflection;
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
    // Potrdila in obvestila po e-pošti (US-33).
    [TestClass]
    public sealed class EPostaTests
    {
        // Torek, 15. 12. 2026 ob 20:00; termin je v četrtek, 17. 12., ob 10:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Termin = new(2026, 12, 17, 10, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);

        private static SportniProstor Lent(TestnaBaza baza)
        {
            var prostor = baza.Dodaj("Športna dvorana Lent", naslov: "Usnjarska ulica 9", cena: 80m);
            prostor.UpravljalecId = "marko";
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static void Uporabnik(TestnaBaza baza, string id = "ana", string? email = "ana@demo.si", string ime = "Ana")
        {
            baza.Kontekst.Users.Add(new ApplicationUser { Id = id, UserName = id, Email = email, Ime = ime });
            baza.Kontekst.SaveChanges();
        }

        private static Rezervacija Rezervacija(SportniProstor prostor, StatusRezervacije status = StatusRezervacije.Potrjena) => new()
        {
            Id = 12,
            SportniProstor = prostor,
            SportniProstorId = prostor.Id,
            UporabnikId = "ana",
            Zacetek = Termin,
            Konec = Termin.AddHours(2),
            Status = status,
            Cena = 160m
        };

        // ---------- Vsebina sporočila ----------

        [TestMethod]
        public void Test_Potrdilo_VsiPodatki()
        {
            var prostor = new SportniProstor
            {
                Naziv = "Športna dvorana Lent", Naslov = "Usnjarska ulica 9", Mesto = "Maribor", Kapaciteta = 300,
                PravilaUporabe = "Čisti copati.\nBrez hrane.", PomembneInformacije = "Vhod z dvorišča."
            };

            var e = EPostaBesedila.Ustvari(Rezervacija(prostor), VrstaObvestila.Potrjena, "ana@demo.si", "Ana", Zdaj);

            Assert.AreEqual("Potrdilo rezervacije #12 – Športna dvorana Lent", e.Zadeva);
            Assert.AreEqual(
                "Pozdravljeni, Ana,\n\n" +
                "vaša rezervacija je potrjena. To sporočilo shranite kot dokazilo o rezervaciji.\n\n" +
                "Podatki o rezervaciji\n" +
                "Številka: #12\n" +
                "Športni prostor: Športna dvorana Lent\n" +
                "Lokacija: Usnjarska ulica 9, Maribor\n" +
                "Datum: četrtek, 17. 12. 2026\n" +
                "Ura: 10:00–12:00 (2 uri)\n" +
                "Status: Potrjena\n" +
                "Cena: 160 €\n" +
                "Plačilo: še ni plačano – znesek 160 € lahko plačate spletno (Moje rezervacije) ali ob prihodu.\n\n" +
                "Pomembne informacije o prostoru\n" +
                "Delovni čas na dan rezervacije: 08:00 – 22:00\n" +
                "Kapaciteta: do 300 oseb\n" +
                "Vhod z dvorišča.\n\n" +
                "Pravila uporabe prostora\n" +
                "– Čisti copati.\n" +
                "– Brez hrane.\n\n" +
                "Rezervacije lahko kadarkoli pregledate v aplikaciji pod »Moje rezervacije«.\n\n" +
                "Lep pozdrav,\nekipa ŠportRezerviraj",
                e.Besedilo);
            Assert.AreEqual("ana@demo.si", e.Prejemnik);
            Assert.AreEqual("ana", e.UporabnikId);
            Assert.AreEqual(Zdaj, e.Poslano);
        }

        [TestMethod]
        [DataRow(VrstaObvestila.Oddana, StatusRezervacije.NeObdelana, "Prejeli smo vašo rezervacijo #12 – Lent", "prejeli smo vašo rezervacijo", "Status: Čaka na potrditev")]
        [DataRow(VrstaObvestila.Zavrnjena, StatusRezervacije.Zavrnjena, "Rezervacija #12 je zavrnjena – Lent", "zavrnil vašo rezervacijo.\n", "Status: Zavrnjena")]
        [DataRow(VrstaObvestila.Preklicana, StatusRezervacije.Preklicana, "Rezervacija #12 je preklicana – Lent", "potrjujemo preklic", "Status: Preklicana")]
        public void Test_Vrste(VrstaObvestila vrsta, StatusRezervacije status, string zadeva, string uvod, string vrsticaStatusa)
        {
            var prostor = new SportniProstor { Naziv = "Lent", Naslov = "Usnjarska ulica 9", Mesto = "Maribor" };

            var e = EPostaBesedila.Ustvari(Rezervacija(prostor, status), vrsta, "ana@demo.si", "Ana", Zdaj);

            Assert.AreEqual(zadeva, e.Zadeva);
            StringAssert.Contains(e.Besedilo, uvod);
            StringAssert.Contains(e.Besedilo, vrsticaStatusa);
        }

        [TestMethod]
        public void Test_ZavrnitevZRazlogomBrezImenaInBrezplacno()
        {
            var prostor = new SportniProstor { Naziv = "Lent", Naslov = "Usnjarska ulica 9", Mesto = "Maribor" };
            var r = Rezervacija(prostor, StatusRezervacije.Zavrnjena);
            r.RazlogZavrnitve = "Turnir";
            r.Cena = 0;
            r.Konec = r.Zacetek.AddHours(1);

            var e = EPostaBesedila.Ustvari(r, VrstaObvestila.Zavrnjena, "ana@demo.si", " ", Zdaj);

            StringAssert.StartsWith(e.Besedilo, "Pozdravljeni,\n");
            StringAssert.Contains(e.Besedilo, "zavrnil vašo rezervacijo. Razlog: Turnir");
            StringAssert.Contains(e.Besedilo, "Ura: 10:00–11:00 (1 ura)");
            StringAssert.Contains(e.Besedilo, "Cena: 0 €\nPlačilo: brezplačno – plačilo ni potrebno.");
        }

        [TestMethod]
        public void Test_Znesek()
        {
            Assert.AreEqual("55.5 €", EPostaBesedila.Znesek(55.5m));
            Assert.AreEqual("160 €", EPostaBesedila.Znesek(160m));
        }

        // ---------- Dodajanje v nabiralnik ----------

        [TestMethod]
        public async Task Test_DodajAsync_SamoZEPostnimNaslovom()
        {
            using var baza = new TestnaBaza();
            var lent = Lent(baza);
            Uporabnik(baza);
            Uporabnik(baza, "brez", email: null);
            var zNaslovom = Rezervacija(lent);
            var brezNaslova = Rezervacija(lent);
            brezNaslova.UporabnikId = "brez";
            var neobstojec = Rezervacija(lent);
            neobstojec.UporabnikId = "nihce";

            await EPostaBesedila.DodajAsync(baza.Kontekst, zNaslovom, VrstaObvestila.Potrjena, Zdaj);
            await EPostaBesedila.DodajAsync(baza.Kontekst, brezNaslova, VrstaObvestila.Potrjena, Zdaj);
            await EPostaBesedila.DodajAsync(baza.Kontekst, neobstojec, VrstaObvestila.Potrjena, Zdaj);

            var dodana = baza.Kontekst.ChangeTracker.Entries<EPostnoSporocilo>().Select(e => e.Entity).ToList();
            Assert.HasCount(1, dodana);
            Assert.AreEqual("ana@demo.si", dodana[0].Prejemnik);
            StringAssert.StartsWith(dodana[0].Besedilo, "Pozdravljeni, Ana,");
        }

        [TestMethod]
        public async Task Test_Rezervacija_PosljePotrdiloObOddajiInPreklicu()
        {
            using var baza = new TestnaBaza();
            var lent = Lent(baza);
            Uporabnik(baza);
            var service = new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj));

            var oddana = await service.UstvariAsync(lent.Id, Termin, "ana", 2);
            await service.PrekliciAsync(oddana.Rezervacija!.Id, "ana");

            var sporocila = baza.Kontekst.EPostnaSporocila.OrderBy(e => e.Id).ToList();
            Assert.HasCount(2, sporocila);
            Assert.AreEqual($"Prejeli smo vašo rezervacijo #{oddana.Rezervacija.Id} – Športna dvorana Lent", sporocila[0].Zadeva);
            StringAssert.Contains(sporocila[0].Besedilo, "Status: Čaka na potrditev");
            StringAssert.Contains(sporocila[0].Besedilo, "Cena: 160 €");
            Assert.AreEqual(oddana.Rezervacija.Id, sporocila[0].RezervacijaId);
            StringAssert.Contains(sporocila[1].Zadeva, "je preklicana");
            StringAssert.Contains(sporocila[1].Besedilo, "Status: Preklicana");
        }

        [TestMethod]
        public async Task Test_Upravljalec_PotrditevInZavrnitevPosljetaSporocilo()
        {
            using var baza = new TestnaBaza();
            var lent = Lent(baza);
            Uporabnik(baza);
            var rezervacije = new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj));
            var prva = (await rezervacije.UstvariAsync(lent.Id, Termin, "ana")).Rezervacija!;
            var druga = (await rezervacije.UstvariAsync(lent.Id, Termin.AddHours(3), "ana")).Rezervacija!;
            var upravljanje = new UpravljanjeRezervacijService(baza.Kontekst, new FiksniCas(Zdaj));

            await upravljanje.PotrdiAsync(prva.Id, Marko);
            await upravljanje.ZavrniAsync(druga.Id, "Turnir", Marko);

            var potrdilo = baza.Kontekst.EPostnaSporocila.Single(e => e.Zadeva.StartsWith("Potrdilo"));
            Assert.AreEqual(prva.Id, potrdilo.RezervacijaId);
            StringAssert.Contains(potrdilo.Besedilo, "Status: Potrjena");
            var zavrnitev = baza.Kontekst.EPostnaSporocila.Single(e => e.Zadeva.Contains("zavrnjena"));
            StringAssert.Contains(zavrnitev.Besedilo, "Razlog: Turnir");
            Assert.AreEqual(4, baza.Kontekst.EPostnaSporocila.Count());
        }

        [TestMethod]
        public async Task Test_SporociloOstaneBrezRezervacije()
        {
            using var baza = new TestnaBaza();
            var lent = Lent(baza);
            Uporabnik(baza);
            var rezervacija = (await new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj)).UstvariAsync(lent.Id, Termin, "ana")).Rezervacija!;

            baza.Kontekst.Rezervacije.Remove(rezervacija);
            await baza.Kontekst.SaveChangesAsync();
            baza.Kontekst.ChangeTracker.Clear();

            Assert.IsNull(baza.Kontekst.EPostnaSporocila.Single().RezervacijaId);
        }

        // ---------- Nabiralnik ----------

        private static EPostnoSporocilo Sporocilo(TestnaBaza baza, string uporabnik, string zadeva, DateTime poslano)
        {
            var e = new EPostnoSporocilo { UporabnikId = uporabnik, Prejemnik = uporabnik + "@demo.si", Zadeva = zadeva, Besedilo = "Besedilo", Poslano = poslano };
            baza.Kontekst.EPostnaSporocila.Add(e);
            baza.Kontekst.SaveChanges();
            return e;
        }

        [TestMethod]
        public async Task Test_Nabiralnik_SamoLastnaNajnovejsaNajprej()
        {
            using var baza = new TestnaBaza();
            Sporocilo(baza, "ana", "Starejše", Zdaj.AddDays(-1));
            Sporocilo(baza, "ana", "Novo A", Zdaj);
            Sporocilo(baza, "ana", "Novo B", Zdaj);
            var tuje = Sporocilo(baza, "luka", "Tuje", Zdaj);
            var service = new EPostaService(baza.Kontekst);

            var seznam = await service.SeznamAsync("ana");

            CollectionAssert.AreEqual(new[] { "Novo B", "Novo A", "Starejše" }, seznam.Select(e => e.Zadeva).ToArray());
            Assert.AreEqual("Novo A", (await service.PridobiAsync(seznam[1].Id, "ana"))!.Zadeva);
            Assert.IsNull(await service.PridobiAsync(tuje.Id, "ana"));
            Assert.IsNull(await service.PridobiAsync(999, "ana"));
        }

        [TestMethod]
        public void Test_EPostaDto()
        {
            var dto = EPostaDto.Iz(new EPostnoSporocilo { Id = 3, Prejemnik = "ana@demo.si", Zadeva = "Z", Besedilo = "B", Poslano = Zdaj, RezervacijaId = 12 });

            Assert.AreEqual(new EPostaDto(3, "ana@demo.si", "Z", "B", Zdaj, 12), dto);
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaEPosta : IEPostaService
        {
            public EPostnoSporocilo? Sporocilo { get; set; } = new() { Id = 3, Zadeva = "Potrdilo" };
            public string? PrejetiUporabnik { get; private set; }

            public Task<IReadOnlyList<EPostnoSporocilo>> SeznamAsync(string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult<IReadOnlyList<EPostnoSporocilo>>([Sporocilo!]);
            }

            public Task<EPostnoSporocilo?> PridobiAsync(int id, string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult(Sporocilo);
            }
        }

        private static ControllerContext Kontekst(string? id = "ana") => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(id is null
                    ? new ClaimsIdentity()
                    : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
            }
        };

        [TestMethod]
        public void Test_Kontrolerja_SamoZaPrijavljene()
        {
            Assert.IsNotNull(typeof(EPostaController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(EPostaApiController).GetCustomAttribute<AuthorizeAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_IndexInPodrobnosti()
        {
            var eposta = new LaznaEPosta();
            var kontroler = new EPostaController(eposta) { ControllerContext = Kontekst() };

            var seznam = (IReadOnlyList<EPostnoSporocilo>)((ViewResult)await kontroler.Index()).Model!;
            var podrobnosti = (EPostnoSporocilo)((ViewResult)await kontroler.Podrobnosti(3)).Model!;

            Assert.HasCount(1, seznam);
            Assert.AreEqual("Potrdilo", podrobnosti.Zadeva);
            Assert.AreEqual("ana", eposta.PrejetiUporabnik);

            eposta.Sporocilo = null;
            Assert.IsInstanceOfType<NotFoundResult>(await kontroler.Podrobnosti(3));
        }

        [TestMethod]
        public async Task Test_Kontroler_BrezIdentitete()
        {
            var eposta = new LaznaEPosta();
            var kontroler = new EPostaController(eposta) { ControllerContext = Kontekst(null) };

            await kontroler.Index();

            Assert.AreEqual(string.Empty, eposta.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Api_SeznamInPodrobnosti()
        {
            var eposta = new LaznaEPosta();
            var api = new EPostaApiController(eposta) { ControllerContext = Kontekst() };

            var seznam = (IReadOnlyList<EPostaDto>)((OkObjectResult)(await api.Seznam()).Result!).Value!;
            var podrobnosti = (EPostaDto)((OkObjectResult)(await api.Podrobnosti(3)).Result!).Value!;

            Assert.AreEqual(3, seznam.Single().Id);
            Assert.AreEqual("Potrdilo", podrobnosti.Zadeva);

            eposta.Sporocilo = null;
            var ni = (NotFoundObjectResult)(await api.Podrobnosti(3)).Result!;
            Assert.AreEqual("E-poštno sporočilo ne obstaja.", ((ProblemDetails)ni.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_BrezIdentitete()
        {
            var eposta = new LaznaEPosta();
            var api = new EPostaApiController(eposta) { ControllerContext = Kontekst(null) };

            await api.Seznam();

            Assert.AreEqual(string.Empty, eposta.PrejetiUporabnik);
        }
    }
}
