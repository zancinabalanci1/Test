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
    // Čakalna lista za zasedene termine (US-17).
    [TestClass]
    public sealed class CakalnaListaTests
    {
        // Torek, 15. 12. 2026 ob 20:00; termin je v četrtek ob 10:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Termin = new(2026, 12, 17, 10, 0, 0);

        private static CakalnaListaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static CakalnaListaPodatki Podatki(SportniProstor prostor, DateTime? zacetek = null, int ure = 1) =>
            new() { ProstorId = prostor.Id, Zacetek = zacetek ?? Termin, TrajanjeUr = ure };

        private static Rezervacija Rezervacija(TestnaBaza baza, SportniProstor prostor, string uporabnik, DateTime? zacetek = null, int ure = 1)
        {
            var z = zacetek ?? Termin;
            var r = new Rezervacija { SportniProstorId = prostor.Id, UporabnikId = uporabnik, Zacetek = z, Konec = z.AddHours(ure), Status = StatusRezervacije.Potrjena };
            baza.Kontekst.Rezervacije.Add(r);
            baza.Kontekst.SaveChanges();
            return r;
        }

        private static void Uporabnik(TestnaBaza baza, string id, string? email)
        {
            baza.Kontekst.Users.Add(new ApplicationUser { Id = id, UserName = id, Email = email, Ime = id });
            baza.Kontekst.SaveChanges();
        }

        private static SportniProstor Tabor(TestnaBaza baza)
        {
            var tabor = baza.Dodaj("Tabor");
            tabor.UpravljalecId = "marko";
            baza.Kontekst.SaveChanges();
            return tabor;
        }

        // ---------- Prijava ----------

        [TestMethod]
        public async Task Test_Prijavi_MestoVVrsti()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            Rezervacija(baza, tabor, "luka");
            var service = Service(baza);

            var ana = await service.PrijaviAsync("ana", Podatki(tabor));
            var maja = await service.PrijaviAsync("maja", Podatki(tabor));

            Assert.AreEqual(IzidCakalneListe.Uspeh, ana.Izid);
            Assert.AreEqual("Prijavljeni ste na čakalno listo za »Tabor«, 17. 12. 2026 10:00–11:00. Ste 1. na seznamu. Ko se termin sprosti, vas obvestimo.", ana.Sporocilo);
            Assert.AreEqual(1, ana.Mesto!.Mesto);
            Assert.AreEqual(2, maja.Mesto!.Mesto);
            Assert.AreEqual(2, maja.Mesto.Cakajocih);
            Assert.AreEqual("Tabor", maja.Mesto.Prostor);
            Assert.IsFalse(maja.Mesto.Sproscen);
            Assert.AreEqual(Zdaj, maja.Mesto.Prijavljeno);

            var ponovno = await service.PrijaviAsync("ana", Podatki(tabor));
            Assert.AreEqual(IzidCakalneListe.Podvojena, ponovno.Izid);
            Assert.AreEqual("Na čakalni listi za ta termin že ste (1. na seznamu).", ponovno.Sporocilo);
            Assert.AreEqual(2, baza.Kontekst.CakalneListe.Count());
        }

        [TestMethod]
        public async Task Test_Prijavi_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            var zaprt = baza.Dodaj("Zaprt", aktiven: false);
            Rezervacija(baza, tabor, "ana");
            baza.Kontekst.BlokadeTerminov.Add(new BlokadaTermina
            {
                SportniProstorId = tabor.Id, Zacetek = Termin.AddHours(4), Konec = Termin.AddHours(6), Razlog = "Turnir", UstvarilId = "marko"
            });
            baza.Kontekst.SaveChanges();
            var service = Service(baza);

            Assert.AreEqual(IzidCakalneListe.NiNajden, (await service.PrijaviAsync("ana", Podatki(zaprt))).Izid);
            var svoj = await service.PrijaviAsync("ana", Podatki(tabor));
            Assert.AreEqual(IzidCakalneListe.Neveljavno, svoj.Izid);
            Assert.AreEqual(CakalnaListaService.SvojTermin, svoj.Sporocilo);
            var prost = await service.PrijaviAsync("ana", Podatki(tabor, Termin.AddHours(2)));
            Assert.AreEqual(IzidCakalneListe.Prost, prost.Izid);
            Assert.AreEqual(CakalnaListaService.ProstTermin, prost.Sporocilo);
            var blokiran = await service.PrijaviAsync("ana", Podatki(tabor, Termin.AddHours(4)));
            Assert.AreEqual(IzidCakalneListe.Neveljavno, blokiran.Izid);
            Assert.AreEqual(RezervacijaService.BlokiranTermin("Turnir"), blokiran.Sporocilo);
            StringAssert.Contains((await service.PrijaviAsync("ana", Podatki(tabor, Zdaj.Date.AddDays(-1).AddHours(10)))).Sporocilo, "preteklosti");
            Assert.AreEqual(0, baza.Kontekst.CakalneListe.Count());
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PrijaviAsync("ana", null!));
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.PrijaviAsync(" ", Podatki(tabor)));
        }

        // ---------- Moja čakalna lista ----------

        [TestMethod]
        public async Task Test_MojeInOdstrani()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            Rezervacija(baza, tabor, "luka");
            Rezervacija(baza, tabor, "luka", Termin.AddDays(1));
            var service = Service(baza);
            await service.PrijaviAsync("maja", Podatki(tabor, Termin.AddDays(1)));
            await service.PrijaviAsync("ana", Podatki(tabor, Termin.AddDays(1)));
            await service.PrijaviAsync("ana", Podatki(tabor));
            baza.Kontekst.CakalneListe.Add(new CakalnaLista { SportniProstorId = tabor.Id, UporabnikId = "ana", Zacetek = Zdaj.AddHours(-3), Konec = Zdaj.AddHours(-2), Prijavljeno = Zdaj });
            baza.Kontekst.SaveChanges();

            var moje = await service.MojeAsync("ana");

            Assert.HasCount(2, moje);
            Assert.AreEqual(Termin, moje[0].Zacetek);
            Assert.AreEqual(1, moje[0].Mesto);
            Assert.AreEqual(2, moje[1].Mesto);
            Assert.IsTrue(await service.OdstraniAsync(moje[0].Id, "ana"));
            Assert.IsFalse(await service.OdstraniAsync(moje[0].Id, "ana"));
            Assert.IsFalse(await service.OdstraniAsync(moje[1].Id, "maja"));
            Assert.HasCount(1, await service.MojeAsync("ana"));
        }

        // ---------- Obvestilo ob sprostitvi ----------

        [TestMethod]
        public async Task Test_PreklicObvestiCakajoce()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            Uporabnik(baza, "luka", "luka@demo.si");
            Uporabnik(baza, "ana", "ana@demo.si");
            Uporabnik(baza, "maja", null);
            var rezervacija = Rezervacija(baza, tabor, "luka");
            var service = Service(baza);
            await service.PrijaviAsync("ana", Podatki(tabor));
            await service.PrijaviAsync("maja", Podatki(tabor));

            var preklic = await new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj)).PrekliciAsync(rezervacija.Id, "luka");

            Assert.IsTrue(preklic.Uspeh);
            var sprostitve = baza.Kontekst.Obvestila.Where(o => o.Vrsta == VrstaObvestila.TerminSproscen).OrderBy(o => o.UporabnikId).ToList();
            CollectionAssert.AreEqual(new[] { "ana", "maja" }, sprostitve.Select(o => o.UporabnikId).ToArray());
            Assert.AreEqual("Termin se je sprostil", sprostitve[0].Naslov);
            StringAssert.StartsWith(sprostitve[0].Besedilo, "Termin 17. 12. 2026 10:00–11:00 v »Tabor«, na katerega ste čakali, je spet prost.");
            Assert.IsNull(sprostitve[0].RezervacijaId);
            var eposta = baza.Kontekst.EPostnaSporocila.Single(e => e.Zadeva.StartsWith("Termin se je sprostil"));
            Assert.AreEqual("ana@demo.si", eposta.Prejemnik);
            Assert.AreEqual("Termin se je sprostil – Tabor", eposta.Zadeva);
            Assert.IsTrue((await service.MojeAsync("ana")).Single().Sproscen);
        }

        [TestMethod]
        public async Task Test_SprostitevSamoProstihTerminov()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            var prva = Rezervacija(baza, tabor, "luka");
            Rezervacija(baza, tabor, "nik", Termin.AddHours(1));
            var service = Service(baza);
            // Ana čaka na dve uri; druga ura ostane zasedena.
            await service.PrijaviAsync("ana", Podatki(tabor, ure: 2));
            await service.PrijaviAsync("maja", Podatki(tabor));
            baza.Kontekst.CakalneListe.Single(c => c.UporabnikId == "maja").Obvescen = Zdaj.AddHours(-1);
            baza.Kontekst.SaveChanges();

            await new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj)).PrekliciAsync(prva.Id, "luka");

            Assert.AreEqual(0, baza.Kontekst.Obvestila.Count(o => o.Vrsta == VrstaObvestila.TerminSproscen));
        }

        [TestMethod]
        public async Task Test_ZavrnitevObvestiCakajoce()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            var rezervacija = Rezervacija(baza, tabor, "luka");
            rezervacija.Status = StatusRezervacije.NeObdelana;
            baza.Kontekst.SaveChanges();
            await Service(baza).PrijaviAsync("ana", Podatki(tabor));

            var izid = await new UpravljanjeRezervacijService(baza.Kontekst, new FiksniCas(Zdaj)).ZavrniAsync(rezervacija.Id, null, new Izvajalec("marko", false));

            Assert.AreEqual(IzidOdlocitve.Uspeh, izid.Izid);
            Assert.AreEqual("ana", baza.Kontekst.Obvestila.Single(o => o.Vrsta == VrstaObvestila.TerminSproscen).UporabnikId);
        }

        [TestMethod]
        public async Task Test_RezervacijaOdstraniSČakalneListe()
        {
            using var baza = new TestnaBaza();
            var tabor = Tabor(baza);
            var rezervacija = Rezervacija(baza, tabor, "luka");
            var service = Service(baza);
            await service.PrijaviAsync("ana", Podatki(tabor));
            await service.PrijaviAsync("maja", Podatki(tabor));
            var rezervacije = new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj));
            await rezervacije.PrekliciAsync(rezervacija.Id, "luka");

            var nova = await rezervacije.UstvariAsync(tabor.Id, Termin, "ana");

            Assert.IsTrue(nova.Uspeh);
            Assert.AreEqual("maja", baza.Kontekst.CakalneListe.Single().UporabnikId);
        }

        [TestMethod]
        public void Test_IkonaInTermin()
        {
            Assert.AreEqual("bi-bell", VrstaObvestila.TerminSproscen.Ikona());
            Assert.AreEqual("text-success", VrstaObvestila.TerminSproscen.Barva());
            Assert.AreEqual("17. 12. 2026 10:00–12:00", CakalnaListaService.Termin(Termin, Termin.AddHours(2)));
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaLista : ICakalnaListaService
        {
            public static readonly MestoNaCakalniListi Mesto = new(5, 1, "Tabor", Termin, Termin.AddHours(1), 2, 3, false, Zdaj);
            public RezultatCakalneListe Rezultat { get; set; } = new(IzidCakalneListe.Uspeh, "Prijavljeni.", Mesto);
            public bool Odstranjen { get; set; } = true;
            public string? Uporabnik { get; private set; }

            public Task<RezultatCakalneListe> PrijaviAsync(string uporabnikId, CakalnaListaPodatki podatki)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Rezultat);
            }

            public Task<IReadOnlyList<MestoNaCakalniListi>> MojeAsync(string uporabnikId) => Task.FromResult<IReadOnlyList<MestoNaCakalniListi>>([Mesto]);

            public Task<bool> OdstraniAsync(int id, string uporabnikId) => Task.FromResult(Odstranjen);
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ana")], "Test"))
        };

        private static CakalnaListaController Kontroler(LaznaLista lista)
        {
            var http = Http();
            return new CakalnaListaController(lista)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public async Task Test_Kontroler()
        {
            Assert.IsNotNull(typeof(CakalnaListaController).GetCustomAttributes(typeof(AuthorizeAttribute), false).SingleOrDefault());
            Assert.IsNotNull(typeof(CakalnaListaApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).SingleOrDefault());
            var lista = new LaznaLista();

            var view = (ViewResult)await Kontroler(lista).Index();
            Assert.HasCount(1, (IReadOnlyList<MestoNaCakalniListi>)view.Model!);

            var kontroler = Kontroler(lista);
            Assert.AreEqual("Index", ((RedirectToActionResult)await kontroler.Prijavi(new CakalnaListaPodatki())).ActionName);
            Assert.AreEqual("Prijavljeni.", kontroler.TempData[RezervacijeController.KljucSporocila]);
            Assert.AreEqual("ana", lista.Uporabnik);

            lista.Rezultat = new(IzidCakalneListe.Prost, CakalnaListaService.ProstTermin);
            var prost = Kontroler(lista);
            await prost.Prijavi(new CakalnaListaPodatki());
            Assert.AreEqual(CakalnaListaService.ProstTermin, prost.TempData[RezervacijeController.KljucNapake]);

            lista.Rezultat = new(IzidCakalneListe.NiNajden, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(lista).Prijavi(new CakalnaListaPodatki()));

            var neveljaven = Kontroler(lista);
            neveljaven.ModelState.AddModelError("Zacetek", "Izberite termin.");
            await neveljaven.Prijavi(new CakalnaListaPodatki());
            Assert.AreEqual("Izberite termin.", neveljaven.TempData[RezervacijeController.KljucNapake]);

            var odstrani = Kontroler(lista);
            Assert.IsInstanceOfType<RedirectToActionResult>(await odstrani.Odstrani(5));
            Assert.AreEqual("Odstranjeni ste s čakalne liste.", odstrani.TempData[RezervacijeController.KljucSporocila]);
            lista.Odstranjen = false;
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(lista).Odstrani(5));
        }

        private static CakalnaListaApiController Api(LaznaLista lista) => new(lista)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        [TestMethod]
        public async Task Test_Api()
        {
            var lista = new LaznaLista();

            var created = (CreatedResult)(await Api(lista).Prijavi(new CakalnaListaPodatki())).Result!;
            Assert.AreEqual("/api/cakalna-lista/5", created.Location);
            Assert.AreSame(LaznaLista.Mesto, created.Value);
            Assert.HasCount(1, (IReadOnlyList<MestoNaCakalniListi>)((OkObjectResult)(await Api(lista).Moje()).Result!).Value!);
            Assert.IsInstanceOfType<NoContentResult>(await Api(lista).Odstrani(5));

            foreach (var (izid, status) in new[] { (IzidCakalneListe.NiNajden, 404), (IzidCakalneListe.Podvojena, 409), (IzidCakalneListe.Prost, 400), (IzidCakalneListe.Neveljavno, 400) })
            {
                lista.Rezultat = new(izid, "Napaka.");
                Assert.AreEqual(status, ((ObjectResult)(await Api(lista).Prijavi(new CakalnaListaPodatki())).Result!).StatusCode);
            }

            lista.Odstranjen = false;
            var napaka = (ObjectResult)await Api(lista).Odstrani(5);
            Assert.AreEqual(404, napaka.StatusCode);
            Assert.AreEqual("Tega vnosa na vaši čakalni listi ni.", ((ProblemDetails)napaka.Value!).Title);
        }
    }
}
