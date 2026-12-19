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
    // Prijava neustreznih vsebin in uporabnikov (US-38).
    [TestClass]
    public sealed class PrijaveTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);

        private sealed class LaznoUpravljanje : IUpravljanjeUporabnikovService
        {
            public RezultatUpravljanja Rezultat { get; set; } = RezultatUpravljanja.Uspesno("Deaktiviran.");
            public string? Deaktiviran { get; private set; }

            public Task<IReadOnlyList<UporabnikVrstica>> SeznamAsync(string? iskanje, string? vloga, bool? aktiven) => throw new NotSupportedException();

            public Task<UporabnikPodrobnostiViewModel?> PodrobnostiAsync(string? id) => throw new NotSupportedException();

            public Task<RezultatUpravljanja> SpremeniVlogoAsync(string? id, string vloga, string izvajalecId) => throw new NotSupportedException();

            public Task<RezultatUpravljanja> NastaviAktivnostAsync(string? id, bool aktiven, string izvajalecId)
            {
                Deaktiviran = id;
                return Task.FromResult(Rezultat);
            }
        }

        private static PrijaveService Service(TestnaBaza baza, LaznoUpravljanje? upravljanje = null) =>
            new(baza.Kontekst, new FiksniCas(Zdaj), upravljanje ?? new LaznoUpravljanje());

        private static void Uporabnik(TestnaBaza baza, string id, string ime, string priimek)
        {
            baza.Kontekst.Users.Add(new ApplicationUser { Id = id, UserName = id, Email = id + "@demo.si", Ime = ime, Priimek = priimek });
            baza.Kontekst.SaveChanges();
        }

        private static Ocena Ocena(TestnaBaza baza, SportniProstor prostor, string avtor, string? mnenje = "Grozno!", int vrednost = 1)
        {
            var ocena = new Ocena { SportniProstorId = prostor.Id, UporabnikId = avtor, Vrednost = vrednost, Mnenje = mnenje, Oddano = Zdaj };
            baza.Kontekst.Ocene.Add(ocena);
            baza.Kontekst.SaveChanges();
            return ocena;
        }

        private static PrijavaPodatki Podatki(int ocenaId, VrstaPrijave vrsta = VrstaPrijave.Ocena, RazlogPrijave razlog = RazlogPrijave.Zaljivo, string? opis = null) =>
            new() { OcenaId = ocenaId, Vrsta = vrsta, Razlog = razlog, Opis = opis };

        private static ResitevPodatki Resitev(OdlocitevPrijave odlocitev, string? opomba = null) => new() { Odlocitev = odlocitev, Opomba = opomba };

        // ---------- Modeli ----------

        [TestMethod]
        public void Test_Validacija_DrugoZahtevaOpis()
        {
            Assert.HasCount(1, Podatki(1, razlog: RazlogPrijave.Drugo, opis: " ").Validate(null!));
            Assert.IsEmpty(Podatki(1, razlog: RazlogPrijave.Drugo, opis: "Kopirano besedilo.").Validate(null!));
            Assert.IsEmpty(Podatki(1, razlog: RazlogPrijave.Zaljivo).Validate(null!));
        }

        [TestMethod]
        public void Test_Dto()
        {
            var p = new PrijavaVsebine
            {
                Id = 4, Vrsta = VrstaPrijave.Uporabnik, OcenaId = 2, Prijavljen = "Ana Novak", Vsebina = "Ocena 1/5", Prostor = "Tabor",
                Razlog = RazlogPrijave.Nadlegovanje, Oddano = Zdaj, Status = StatusPrijave.Zavrnjena, Odlocitev = "Ni kršitve.", Obravnavano = Zdaj
            };

            var dto = PrijavaDto.Iz(p);

            Assert.AreEqual("Neustrezen uporabnik", dto.VrstaOpis);
            Assert.AreEqual("Nadlegovanje drugih uporabnikov", dto.RazlogOpis);
            Assert.AreEqual("Zavrnjena", dto.StatusOpis);
            Assert.AreEqual("Ni kršitve.", dto.Odlocitev);
            Assert.IsEmpty(new PrijaveViewModel().Prijave);
        }

        // ---------- Oddaja ----------

        [TestMethod]
        public async Task Test_Oddaj_Mnenje()
        {
            using var baza = new TestnaBaza();
            var tabor = baza.Dodaj("Tabor");
            Uporabnik(baza, "ana", "Ana", "Novak");
            var ocena = Ocena(baza, tabor, "ana");

            var rezultat = await Service(baza).OddajAsync("luka", Podatki(ocena.Id, opis: "  Žali upravljalca.  "));

            Assert.AreEqual(IzidPrijave.Uspeh, rezultat.Izid);
            Assert.AreEqual("Hvala! Mnenje ste prijavili administratorju, ki ga bo pregledal.", rezultat.Sporocilo);
            var p = baza.Kontekst.Prijave.Single();
            Assert.AreEqual("luka", p.PrijaviteljId);
            Assert.AreEqual(VrstaPrijave.Ocena, p.Vrsta);
            Assert.AreEqual(ocena.Id, p.OcenaId);
            Assert.AreEqual("ana", p.PrijavljenUporabnikId);
            Assert.AreEqual("Ana Novak", p.Prijavljen);
            Assert.AreEqual("Ocena 1/5: Grozno!", p.Vsebina);
            Assert.AreEqual("Tabor", p.Prostor);
            Assert.AreEqual("Žali upravljalca.", p.Opis);
            Assert.AreEqual(StatusPrijave.Odprta, p.Status);
            Assert.AreEqual(Zdaj, p.Oddano);
        }

        [TestMethod]
        public async Task Test_Oddaj_Uporabnik()
        {
            using var baza = new TestnaBaza();
            var tabor = baza.Dodaj("Tabor");
            Uporabnik(baza, "ana", "Ana", "Novak");
            var ocena = Ocena(baza, tabor, "ana", mnenje: null, vrednost: 2);

            var rezultat = await Service(baza).OddajAsync("luka", Podatki(ocena.Id, VrstaPrijave.Uporabnik, RazlogPrijave.Nadlegovanje, " "));

            Assert.AreEqual("Hvala! Uporabnika Ana N. ste prijavili administratorju, ki bo prijavo pregledal.", rezultat.Sporocilo);
            Assert.AreEqual("Ocena 2/5 brez mnenja", rezultat.Prijava!.Vsebina);
            Assert.IsNull(rezultat.Prijava.Opis);
        }

        [TestMethod]
        public async Task Test_Oddaj_IzbrisanAvtor()
        {
            using var baza = new TestnaBaza();
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "izbrisan");

            var rezultat = await Service(baza).OddajAsync("luka", Podatki(ocena.Id, VrstaPrijave.Uporabnik));

            Assert.AreEqual("Neznan uporabnik", rezultat.Prijava!.Prijavljen);
            StringAssert.Contains(rezultat.Sporocilo, "Uporabnika Uporabnik ste prijavili");
        }

        [TestMethod]
        public async Task Test_Oddaj_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var tabor = baza.Dodaj("Tabor");
            var prva = Ocena(baza, tabor, "ana");
            var druga = Ocena(baza, baza.Dodaj("Lent"), "ana");
            var service = Service(baza);

            Assert.AreEqual(IzidPrijave.NiNajdena, (await service.OddajAsync("luka", Podatki(999))).Izid);
            var svoja = await service.OddajAsync("ana", Podatki(prva.Id));
            Assert.AreEqual(IzidPrijave.Neveljavno, svoja.Izid);
            Assert.AreEqual(PrijaveService.SvojaVsebina, svoja.Sporocilo);

            await service.OddajAsync("luka", Podatki(prva.Id));
            await service.OddajAsync("luka", Podatki(prva.Id, VrstaPrijave.Uporabnik));
            var podvojena = await service.OddajAsync("luka", Podatki(prva.Id));
            Assert.AreEqual(IzidPrijave.Podvojena, podvojena.Izid);
            Assert.AreEqual(PrijaveService.ZePrijavljeno, podvojena.Sporocilo);
            // Istega uporabnika ni mogoče prijaviti dvakrat, tudi prek drugega mnenja.
            Assert.AreEqual(IzidPrijave.Podvojena, (await service.OddajAsync("luka", Podatki(druga.Id, VrstaPrijave.Uporabnik))).Izid);
            // Drugo mnenje istega avtorja pa je mogoče prijaviti.
            Assert.AreEqual(IzidPrijave.Uspeh, (await service.OddajAsync("luka", Podatki(druga.Id))).Izid);
            // Druga oseba lahko prijavi isto mnenje.
            Assert.AreEqual(IzidPrijave.Uspeh, (await service.OddajAsync("maja", Podatki(prva.Id))).Izid);
            Assert.AreEqual(4, baza.Kontekst.Prijave.Count());
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.OddajAsync("luka", null!));
        }

        [TestMethod]
        public async Task Test_Oddaj_PoObravnaviZnova()
        {
            using var baza = new TestnaBaza();
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "ana");
            var service = Service(baza);
            var prva = await service.OddajAsync("luka", Podatki(ocena.Id));
            await service.ResiAsync(prva.Prijava!.Id, Resitev(OdlocitevPrijave.Zavrni), "admin");

            Assert.AreEqual(IzidPrijave.Uspeh, (await service.OddajAsync("luka", Podatki(ocena.Id))).Izid);
        }

        // ---------- Pregled ----------

        [TestMethod]
        public async Task Test_SeznamInMoje()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza, "luka", "Luka", "Kranjc");
            var tabor = baza.Dodaj("Tabor");
            var ocena = Ocena(baza, tabor, "ana");
            baza.Kontekst.Prijave.AddRange(
                new PrijavaVsebine { PrijaviteljId = "luka", PrijavljenUporabnikId = "ana", OcenaId = ocena.Id, Oddano = Zdaj.AddDays(-2), Status = StatusPrijave.Odprta },
                new PrijavaVsebine { PrijaviteljId = "luka", PrijavljenUporabnikId = "ana", Oddano = Zdaj, Status = StatusPrijave.Resena },
                new PrijavaVsebine { PrijaviteljId = "izbrisan", PrijavljenUporabnikId = "ana", Oddano = Zdaj.AddDays(-1), Status = StatusPrijave.Odprta });
            baza.Kontekst.SaveChanges();
            var service = Service(baza);

            var vse = await service.SeznamAsync(null);
            var resene = await service.SeznamAsync(StatusPrijave.Resena);
            var moje = await service.MojeAsync("luka");

            // Odprte najprej, nato najnovejše.
            CollectionAssert.AreEqual(new[] { "", "Luka Kranjc", "Luka Kranjc" }, vse.Select(v => v.Prijavitelj).ToArray());
            CollectionAssert.AreEqual(new[] { StatusPrijave.Odprta, StatusPrijave.Odprta, StatusPrijave.Resena }, vse.Select(v => v.Prijava.Status).ToArray());
            Assert.HasCount(1, resene);
            CollectionAssert.AreEqual(new[] { Zdaj, Zdaj.AddDays(-2) }, moje.Select(p => p.Oddano).ToArray());
            Assert.AreEqual(2, await service.SteviloOdprtihAsync());
            Assert.AreEqual(ocena.Id, (await service.PridobiAsync(vse[1].Prijava.Id))!.OcenaId);
            Assert.IsNull(await service.PridobiAsync(999));
        }

        // ---------- Obravnava ----------

        [TestMethod]
        public async Task Test_Resi_Zavrni()
        {
            using var baza = new TestnaBaza();
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "ana");
            var service = Service(baza);
            var prijava = (await service.OddajAsync("luka", Podatki(ocena.Id))).Prijava!;

            var rezultat = await service.ResiAsync(prijava.Id, Resitev(OdlocitevPrijave.Zavrni, "  "), "admin");

            Assert.AreEqual(IzidPrijave.Uspeh, rezultat.Izid);
            Assert.AreEqual("Prijava je zavrnjena.", rezultat.Sporocilo);
            var p = baza.Kontekst.Prijave.Single();
            Assert.AreEqual(StatusPrijave.Zavrnjena, p.Status);
            Assert.AreEqual("Administrator ni ugotovil kršitve.", p.Odlocitev);
            Assert.AreEqual("admin", p.ObravnavalId);
            Assert.AreEqual(Zdaj, p.Obravnavano);
            Assert.AreEqual(1, baza.Kontekst.Ocene.Count());

            var ponovno = await service.ResiAsync(prijava.Id, Resitev(OdlocitevPrijave.Odstrani), "admin");
            Assert.AreEqual(IzidPrijave.ZeObravnavana, ponovno.Izid);
            Assert.AreEqual(PrijaveService.ZeObravnavana, ponovno.Sporocilo);
            Assert.AreEqual(IzidPrijave.NiNajdena, (await service.ResiAsync(999, Resitev(OdlocitevPrijave.Zavrni), "admin")).Izid);
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.ResiAsync(prijava.Id, null!, "admin"));
        }

        [TestMethod]
        public async Task Test_Resi_OdstraniMnenje()
        {
            using var baza = new TestnaBaza();
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "ana");
            var service = Service(baza);
            var prva = (await service.OddajAsync("luka", Podatki(ocena.Id))).Prijava!;
            await service.OddajAsync("maja", Podatki(ocena.Id));
            var uporabnika = (await service.OddajAsync("maja", Podatki(ocena.Id, VrstaPrijave.Uporabnik))).Prijava!;

            var rezultat = await service.ResiAsync(prva.Id, Resitev(OdlocitevPrijave.Odstrani, " Žaljivo do osebja. "), "admin");

            Assert.AreEqual("Prijava je rešena. Mnenje je odstranjeno. Rešene so tudi druge prijave iste vsebine (1).", rezultat.Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.Ocene.Count());
            var prijave = baza.Kontekst.Prijave.OrderBy(p => p.Id).ToList();
            Assert.IsTrue(prijave.Take(2).All(p => p.Status == StatusPrijave.Resena && p.Odlocitev == "Žaljivo do osebja." && p.OcenaId == null));
            // Prijava uporabnika ostane odprta.
            Assert.AreEqual(StatusPrijave.Odprta, prijave[2].Status);
            Assert.AreEqual(uporabnika.Id, prijave[2].Id);
        }

        [TestMethod]
        public async Task Test_Resi_MnenjeZeIzbrisano()
        {
            using var baza = new TestnaBaza();
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "ana");
            var service = Service(baza);
            var prijava = (await service.OddajAsync("luka", Podatki(ocena.Id))).Prijava!;
            baza.Kontekst.Ocene.Remove(ocena);
            baza.Kontekst.SaveChanges();

            var rezultat = await service.ResiAsync(prijava.Id, Resitev(OdlocitevPrijave.Odstrani), "admin");

            Assert.AreEqual("Prijava je rešena. Mnenje je odstranjeno.", rezultat.Sporocilo);
            Assert.AreEqual(StatusPrijave.Resena, baza.Kontekst.Prijave.Single().Status);
        }

        [TestMethod]
        public async Task Test_Resi_DeaktivirajUporabnika()
        {
            using var baza = new TestnaBaza();
            var upravljanje = new LaznoUpravljanje();
            var tabor = baza.Dodaj("Tabor");
            var prva = Ocena(baza, tabor, "ana");
            var druga = Ocena(baza, baza.Dodaj("Lent"), "ana");
            var service = Service(baza, upravljanje);
            var prijava = (await service.OddajAsync("luka", Podatki(prva.Id, VrstaPrijave.Uporabnik))).Prijava!;
            await service.OddajAsync("maja", Podatki(druga.Id, VrstaPrijave.Uporabnik));

            var rezultat = await service.ResiAsync(prijava.Id, Resitev(OdlocitevPrijave.Odstrani), "admin");

            Assert.AreEqual("Prijava je rešena. Uporabnik je deaktiviran. Rešene so tudi druge prijave iste vsebine (1).", rezultat.Sporocilo);
            Assert.AreEqual("ana", upravljanje.Deaktiviran);
            Assert.IsTrue(baza.Kontekst.Prijave.All(p => p.Status == StatusPrijave.Resena));
            Assert.AreEqual(2, baza.Kontekst.Ocene.Count());
        }

        [TestMethod]
        public async Task Test_Resi_DeaktivacijaNiMogoca()
        {
            using var baza = new TestnaBaza();
            var upravljanje = new LaznoUpravljanje { Rezultat = RezultatUpravljanja.Zavrnjeno("Svojega računa ne morete deaktivirati.") };
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "admin");
            var service = Service(baza, upravljanje);
            var prijava = (await service.OddajAsync("luka", Podatki(ocena.Id, VrstaPrijave.Uporabnik))).Prijava!;

            var rezultat = await service.ResiAsync(prijava.Id, Resitev(OdlocitevPrijave.Odstrani), "admin");

            Assert.AreEqual(IzidPrijave.Neveljavno, rezultat.Izid);
            Assert.AreEqual("Svojega računa ne morete deaktivirati.", rezultat.Sporocilo);
            Assert.AreEqual(StatusPrijave.Odprta, baza.Kontekst.Prijave.Single().Status);
        }

        [TestMethod]
        public async Task Test_Resi_ZResnicnoDeaktivacijo()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza, "ana", "Ana", "Novak");
            var upravljanje = new UpravljanjeUporabnikovService(TestnaIdentiteta.UserManager(baza), baza.Kontekst, new FiksniCas(Zdaj));
            var ocena = Ocena(baza, baza.Dodaj("Tabor"), "ana");
            var service = new PrijaveService(baza.Kontekst, new FiksniCas(Zdaj), upravljanje);
            var prijava = (await service.OddajAsync("luka", Podatki(ocena.Id, VrstaPrijave.Uporabnik))).Prijava!;

            await service.ResiAsync(prijava.Id, Resitev(OdlocitevPrijave.Odstrani), "admin");

            Assert.IsFalse(baza.Kontekst.Users.Single().Aktiven);
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznePrijave : IPrijaveService
        {
            public static readonly PrijavaVsebine Primer = new() { Id = 7, PrijaviteljId = "luka", Vrsta = VrstaPrijave.Ocena, Prijavljen = "Ana Novak", Oddano = Zdaj };
            public RezultatPrijave Rezultat { get; set; } = new(IzidPrijave.Uspeh, "Hvala!", Primer);
            public StatusPrijave? Filter { get; private set; }
            public string? Uporabnik { get; private set; }

            public Task<RezultatPrijave> OddajAsync(string prijaviteljId, PrijavaPodatki podatki)
            {
                Uporabnik = prijaviteljId;
                return Task.FromResult(Rezultat);
            }

            public Task<IReadOnlyList<PrijavaVsebine>> MojeAsync(string prijaviteljId) =>
                Task.FromResult<IReadOnlyList<PrijavaVsebine>>([Primer]);

            public Task<IReadOnlyList<PrijavaVrstica>> SeznamAsync(StatusPrijave? status)
            {
                Filter = status;
                return Task.FromResult<IReadOnlyList<PrijavaVrstica>>([new PrijavaVrstica(Primer, "Luka K")]);
            }

            public Task<PrijavaVsebine?> PridobiAsync(int id) => Task.FromResult(id == 7 ? Primer : null);

            public Task<int> SteviloOdprtihAsync() => Task.FromResult(3);

            public Task<RezultatPrijave> ResiAsync(int id, ResitevPodatki podatki, string administratorId)
            {
                Uporabnik = administratorId;
                return Task.FromResult(Rezultat);
            }
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "luka")], "Test"))
        };

        private static PrijaveController Kontroler(LaznePrijave prijave)
        {
            var http = Http();
            return new PrijaveController(prijave)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_Dostop()
        {
            string? Vloge(Type t, string metoda) => t.GetMethod(metoda)!.GetCustomAttribute<AuthorizeAttribute>()?.Roles;

            Assert.IsNotNull(typeof(PrijaveController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(PrijaveApiController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.AreEqual("Administrator", Vloge(typeof(PrijaveController), nameof(PrijaveController.Index)));
            Assert.AreEqual("Administrator", Vloge(typeof(PrijaveController), nameof(PrijaveController.Resi)));
            Assert.IsNull(Vloge(typeof(PrijaveController), nameof(PrijaveController.Oddaj)));
            Assert.AreEqual("Administrator", Vloge(typeof(PrijaveApiController), nameof(PrijaveApiController.Seznam)));
            Assert.AreEqual("Administrator", Vloge(typeof(PrijaveApiController), nameof(PrijaveApiController.Podrobnosti)));
            Assert.AreEqual("Administrator", Vloge(typeof(PrijaveApiController), nameof(PrijaveApiController.Resi)));
            Assert.IsNull(Vloge(typeof(PrijaveApiController), nameof(PrijaveApiController.Moje)));
        }

        [TestMethod]
        public async Task Test_Kontroler_Oddaj()
        {
            var prijave = new LaznePrijave();
            var kontroler = Kontroler(prijave);

            var preusmeritev = (RedirectToActionResult)await kontroler.Oddaj(3, Podatki(1));

            Assert.AreEqual("Podrobnosti", preusmeritev.ActionName);
            Assert.AreEqual("Prostori", preusmeritev.ControllerName);
            Assert.AreEqual("ocene", preusmeritev.Fragment);
            Assert.AreEqual(3, preusmeritev.RouteValues!["id"]);
            Assert.AreEqual("Hvala!", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual("luka", prijave.Uporabnik);

            prijave.Rezultat = new(IzidPrijave.Podvojena, PrijaveService.ZePrijavljeno);
            var podvojena = Kontroler(prijave);
            await podvojena.Oddaj(3, Podatki(1));
            Assert.AreEqual(PrijaveService.ZePrijavljeno, podvojena.TempData[RezervacijeController.KljucNapake]);

            prijave.Rezultat = new(IzidPrijave.NiNajdena, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(prijave).Oddaj(3, Podatki(1)));

            var neveljaven = Kontroler(prijave);
            neveljaven.ModelState.AddModelError("Razlog", "Izberite razlog prijave.");
            Assert.IsInstanceOfType<RedirectToActionResult>(await neveljaven.Oddaj(3, Podatki(1)));
            Assert.AreEqual("Izberite razlog prijave.", neveljaven.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var prijave = new LaznePrijave();

            var view = (ViewResult)await Kontroler(prijave).Index(null);
            var model = (PrijaveViewModel)view.Model!;
            Assert.AreEqual(StatusPrijave.Odprta, model.Status);
            Assert.AreEqual(3, model.Odprte);
            Assert.HasCount(1, model.Prijave);

            await Kontroler(prijave).Index(StatusPrijave.Resena);
            Assert.AreEqual(StatusPrijave.Resena, prijave.Filter);
            var vse = (ViewResult)await Kontroler(prijave).Index(StatusPrijave.Resena, vse: true);
            Assert.IsNull(((PrijaveViewModel)vse.Model!).Status);
            Assert.IsNull(prijave.Filter);
        }

        [TestMethod]
        public async Task Test_Kontroler_Resi()
        {
            var prijave = new LaznePrijave();
            var kontroler = Kontroler(prijave);

            var preusmeritev = (RedirectToActionResult)await kontroler.Resi(7, Resitev(OdlocitevPrijave.Zavrni));

            Assert.AreEqual("Index", preusmeritev.ActionName);
            Assert.AreEqual("Hvala!", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual("luka", prijave.Uporabnik);

            prijave.Rezultat = new(IzidPrijave.ZeObravnavana, PrijaveService.ZeObravnavana);
            var obravnavana = Kontroler(prijave);
            await obravnavana.Resi(7, Resitev(OdlocitevPrijave.Zavrni));
            Assert.AreEqual(PrijaveService.ZeObravnavana, obravnavana.TempData[RezervacijeController.KljucNapake]);

            prijave.Rezultat = new(IzidPrijave.NiNajdena, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(prijave).Resi(7, Resitev(OdlocitevPrijave.Zavrni)));

            var neveljaven = Kontroler(prijave);
            neveljaven.ModelState.AddModelError("Odlocitev", "Izberite odločitev.");
            Assert.IsInstanceOfType<RedirectToActionResult>(await neveljaven.Resi(7, new ResitevPodatki()));
            Assert.AreEqual("Izberite odločitev.", neveljaven.TempData[RezervacijeController.KljucNapake]);
        }

        private static PrijaveApiController Api(LaznePrijave prijave) => new(prijave)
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
        public async Task Test_Api_Oddaj()
        {
            var prijave = new LaznePrijave();

            var created = (CreatedResult)(await Api(prijave).Oddaj(Podatki(1))).Result!;
            Assert.AreEqual("/api/prijave/7", created.Location);
            Assert.AreEqual(7, ((PrijavaDto)created.Value!).Id);

            prijave.Rezultat = new(IzidPrijave.NiNajdena, "Ni.");
            PreveriNapako((await Api(prijave).Oddaj(Podatki(1))).Result, 404, "Ni.");
            prijave.Rezultat = new(IzidPrijave.Podvojena, "Že.");
            PreveriNapako((await Api(prijave).Oddaj(Podatki(1))).Result, 409, "Že.");
            prijave.Rezultat = new(IzidPrijave.Neveljavno, "Svoje.");
            PreveriNapako((await Api(prijave).Oddaj(Podatki(1))).Result, 400, "Svoje.");
        }

        [TestMethod]
        public async Task Test_Api_Pregled()
        {
            var prijave = new LaznePrijave();

            var moje = (OkObjectResult)(await Api(prijave).Moje()).Result!;
            Assert.HasCount(1, (IReadOnlyList<PrijavaDto>)moje.Value!);
            var seznam = (OkObjectResult)(await Api(prijave).Seznam(StatusPrijave.Odprta)).Result!;
            Assert.HasCount(1, (IReadOnlyList<PrijavaDto>)seznam.Value!);
            Assert.AreEqual(StatusPrijave.Odprta, prijave.Filter);
            Assert.IsInstanceOfType<OkObjectResult>((await Api(prijave).Podrobnosti(7)).Result);
            PreveriNapako((await Api(prijave).Podrobnosti(8)).Result, 404, PrijaveService.NeobstojecaPrijava);
        }

        [TestMethod]
        public async Task Test_Api_Resi()
        {
            var prijave = new LaznePrijave();

            Assert.IsInstanceOfType<OkObjectResult>((await Api(prijave).Resi(7, Resitev(OdlocitevPrijave.Odstrani))).Result);
            prijave.Rezultat = new(IzidPrijave.ZeObravnavana, "Že.");
            PreveriNapako((await Api(prijave).Resi(7, Resitev(OdlocitevPrijave.Odstrani))).Result, 409, "Že.");
            prijave.Rezultat = new(IzidPrijave.Neveljavno, "Ne gre.");
            PreveriNapako((await Api(prijave).Resi(7, Resitev(OdlocitevPrijave.Odstrani))).Result, 400, "Ne gre.");
        }
    }
}
