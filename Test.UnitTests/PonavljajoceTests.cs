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
    // Ponavljajoče se (sezonske) rezervacije (US-13).
    [TestClass]
    public sealed class PonavljajoceTests
    {
        // Torek, 15. 12. 2026 ob 20:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);

        private static PonavljajoceService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        // Četrtki od 10. 12. 2026 do 7. 1. 2027 ob 10:00.
        private static SerijaPodatki Serija(SportniProstor prostor, DateOnly? od = null, DateOnly? doo = null, DneviTedna dan = DneviTedna.Četrtek) => new()
        {
            ProstorId = prostor.Id,
            Dan = dan,
            Ura = 10,
            TrajanjeUr = 1,
            Od = od ?? new DateOnly(2026, 12, 8),
            Do = doo ?? new DateOnly(2027, 1, 7)
        };

        private static SportniProstor PripraviTabor(TestnaBaza baza)
        {
            var tabor = baza.Dodaj("Tabor");
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = tabor.Id, UporabnikId = "luka", Status = StatusRezervacije.Potrjena,
                Zacetek = new DateTime(2026, 12, 24, 10, 0, 0), Konec = new DateTime(2026, 12, 24, 11, 0, 0)
            });
            baza.Kontekst.BlokadeTerminov.Add(new BlokadaTermina
            {
                SportniProstorId = tabor.Id, Zacetek = new DateTime(2026, 12, 31, 8, 0, 0), Konec = new DateTime(2026, 12, 31, 22, 0, 0),
                Razlog = "Silvestrovo", UstvarilId = "marko"
            });
            baza.Kontekst.Users.Add(new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana" });
            baza.Kontekst.SaveChanges();
            return tabor;
        }

        // ---------- Podatki ----------

        [TestMethod]
        public void Test_Validacija()
        {
            var tabor = new SportniProstor { Id = 1 };

            Assert.IsEmpty(Serija(tabor).Validate(null!));
            Assert.AreEqual("Izberite en dan v tednu.", Serija(tabor, dan: DneviTedna.Vikend).Validate(null!).Single().ErrorMessage);
            Assert.AreEqual("Končni datum mora biti enak ali poznejši od začetnega.",
                Serija(tabor, new DateOnly(2027, 1, 7), new DateOnly(2026, 12, 8)).Validate(null!).Single().ErrorMessage);
            Assert.IsEmpty(new SerijaPodatki().Validate(null!));
        }

        [TestMethod]
        public async Task Test_Prostor()
        {
            using var baza = new TestnaBaza();
            var tabor = baza.Dodaj("Tabor");
            var zaprt = baza.Dodaj("Zaprt", aktiven: false);

            Assert.AreEqual("Tabor", (await Service(baza).ProstorAsync(tabor.Id))!.Naziv);
            Assert.IsNull(await Service(baza).ProstorAsync(zaprt.Id));
            Assert.IsEmpty(new SerijaPodatki { Od = new DateOnly(2027, 1, 1) }.Validate(null!));
        }

        [TestMethod]
        public void Test_Zacetki()
        {
            var zacetki = Serija(new SportniProstor()).Zacetki();

            Assert.HasCount(5, zacetki);
            Assert.AreEqual(new DateTime(2026, 12, 10, 10, 0, 0), zacetki[0]);
            Assert.AreEqual(new DateTime(2027, 1, 7, 10, 0, 0), zacetki[4]);
            Assert.IsTrue(zacetki.All(z => z.DayOfWeek == DayOfWeek.Thursday));
        }

        // ---------- Preverjanje ----------

        [TestMethod]
        public async Task Test_Preveri()
        {
            using var baza = new TestnaBaza();
            var tabor = PripraviTabor(baza);

            var rezultat = await Service(baza).PreveriAsync(Serija(tabor));

            Assert.AreEqual(IzidSerije.Uspeh, rezultat.Izid);
            var p = rezultat.Predogled!;
            Assert.AreEqual("Tabor", p.Prostor);
            CollectionAssert.AreEqual(new[] { false, true, false, false, true }, p.Termini.Select(t => t.Prost).ToArray());
            StringAssert.Contains(p.Termini[0].Razlog, "preteklosti");
            Assert.AreEqual("Termin je že zaseden.", p.Termini[2].Razlog);
            Assert.AreEqual("Termin je zaprt (Silvestrovo).", p.Termini[3].Razlog);
            Assert.IsNull(p.Termini[1].Razlog);
            Assert.AreEqual(2, p.Prostih);
            Assert.AreEqual(3, p.Zasedenih);
            Assert.AreEqual(40m, p.SkupnaCena);
            Assert.AreEqual("Prostih je 2 od 5 terminov. Zasedeni termini bodo izpuščeni.", rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Preveri_VsiProsti()
        {
            using var baza = new TestnaBaza();
            var tabor = PripraviTabor(baza);

            var rezultat = await Service(baza).PreveriAsync(Serija(tabor, new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 20)));

            Assert.AreEqual("Vseh 1 terminov je prostih.", rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Preveri_Neveljavno()
        {
            using var baza = new TestnaBaza();
            var tabor = baza.Dodaj("Tabor");
            var zaprt = baza.Dodaj("Zaprt", aktiven: false);
            var service = Service(baza);

            Assert.AreEqual(IzidSerije.NiNajden, (await service.PreveriAsync(Serija(zaprt))).Izid);
            var brez = await service.PreveriAsync(Serija(tabor, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22)));
            Assert.AreEqual(IzidSerije.Neveljavno, brez.Izid);
            Assert.AreEqual(PonavljajoceService.BrezTerminov, brez.Sporocilo);
            var prevec = await service.PreveriAsync(Serija(tabor, new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)));
            Assert.AreEqual(PonavljajoceService.PrevecTerminov, prevec.Sporocilo);
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PreveriAsync(null!));
        }

        // ---------- Oddaja serije ----------

        [TestMethod]
        public async Task Test_Ustvari()
        {
            using var baza = new TestnaBaza();
            var tabor = PripraviTabor(baza);

            var rezultat = await Service(baza).UstvariAsync(Serija(tabor), "ana");

            Assert.AreEqual(IzidSerije.Uspeh, rezultat.Izid);
            Assert.AreEqual("Oddali ste ponavljajočo rezervacijo 2 terminov za »Tabor« (40 €). Upravljalec bo termine pregledal. Izpuščenih zasedenih terminov: 3.", rezultat.Sporocilo);
            var nove = baza.Kontekst.Rezervacije.Where(r => r.UporabnikId == "ana").OrderBy(r => r.Zacetek).ToList();
            Assert.HasCount(2, nove);
            Assert.IsTrue(nove.All(r => r.Serija == rezultat.Serija && r.Status == StatusRezervacije.NeObdelana && r.Cena == 20m));
            Assert.AreEqual(new DateTime(2026, 12, 17, 10, 0, 0), nove[0].Zacetek);
            Assert.AreEqual(new DateTime(2027, 1, 7, 11, 0, 0), nove[1].Konec);

            var eposta = baza.Kontekst.EPostnaSporocila.Single();
            Assert.AreEqual("Prejeli smo vašo ponavljajočo rezervacijo – Tabor", eposta.Zadeva);
            Assert.AreEqual(nove[0].Id, eposta.RezervacijaId);
            StringAssert.StartsWith(eposta.Besedilo, "Pozdravljeni, Ana,\n");
            StringAssert.Contains(eposta.Besedilo, $"– #{nove[0].Id}: 17. 12. 2026 10:00–11:00, 20 €");
            StringAssert.Contains(eposta.Besedilo, "– izpuščeno 24. 12. 2026 10:00–11:00: Termin je že zaseden.");
            StringAssert.Contains(eposta.Besedilo, "Skupna cena: 40 €");
        }

        [TestMethod]
        public async Task Test_Ustvari_VsiProstiBrezEPoste()
        {
            using var baza = new TestnaBaza();
            var tabor = baza.Dodaj("Tabor");

            var rezultat = await Service(baza).UstvariAsync(Serija(tabor, new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 20)), "nihce");

            Assert.AreEqual("Oddali ste ponavljajočo rezervacijo 1 terminov za »Tabor« (20 €). Upravljalec bo termine pregledal.", rezultat.Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.EPostnaSporocila.Count());
        }

        [TestMethod]
        public async Task Test_Ustvari_Neuspesno()
        {
            using var baza = new TestnaBaza();
            var tabor = PripraviTabor(baza);
            var service = Service(baza);
            await service.UstvariAsync(Serija(tabor), "ana");

            var ponovno = await service.UstvariAsync(Serija(tabor), "ana");

            Assert.AreEqual(IzidSerije.NiProstih, ponovno.Izid);
            Assert.AreEqual(PonavljajoceService.NiProstih, ponovno.Sporocilo);
            Assert.AreEqual(5, ponovno.Predogled!.Zasedenih);
            Assert.AreEqual(IzidSerije.Neveljavno, (await service.UstvariAsync(Serija(tabor, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22)), "ana")).Izid);
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.UstvariAsync(Serija(tabor), " "));
        }

        [TestMethod]
        public void Test_Potrdilo_BrezImena()
        {
            var prostor = new SportniProstor { Naziv = "Tabor", Naslov = "N", Mesto = "M" };

            StringAssert.StartsWith(PonavljajoceService.Potrdilo(" ", prostor, new PredogledSerije(1, "Tabor", []), []), "Pozdravljeni,\n");
        }

        // ---------- Kontrolerja ----------

        private sealed class LazneSerije : IPonavljajoceService
        {
            public static readonly SportniProstor Tabor = new() { Id = 3, Naziv = "Tabor" };
            public static readonly PredogledSerije Predogled = new(3, "Tabor",
                [new TerminSerije(Zdaj, Zdaj.AddHours(1), true, null, 20m), new TerminSerije(Zdaj.AddDays(7), Zdaj.AddDays(7).AddHours(1), false, "Zaseden.", 20m)]);
            public RezultatSerije Rezultat { get; set; } = new(IzidSerije.Uspeh, "V redu.", Predogled,
                [new Rezervacija { Id = 11 }], "serija-1");
            public bool ProstorObstaja { get; set; } = true;
            public string? Uporabnik { get; private set; }

            public Task<SportniProstor?> ProstorAsync(int prostorId) => Task.FromResult(ProstorObstaja && prostorId == 3 ? Tabor : null);

            public Task<RezultatSerije> PreveriAsync(SerijaPodatki podatki) => Task.FromResult(Rezultat);

            public Task<RezultatSerije> UstvariAsync(SerijaPodatki podatki, string uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Rezultat);
            }
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ana")], "Test"))
        };

        private static PonavljajoceController Kontroler(LazneSerije serije)
        {
            var http = Http();
            return new PonavljajoceController(serije)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        private static SerijaPodatki Podatki() => new() { ProstorId = 3 };

        [TestMethod]
        public void Test_Kontrolerja_ZahtevataPrijavo()
        {
            Assert.IsNotNull(typeof(PonavljajoceController).GetCustomAttributes(typeof(AuthorizeAttribute), false).SingleOrDefault());
            Assert.IsNotNull(typeof(PonavljajoceApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).SingleOrDefault());
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var view = (ViewResult)await Kontroler(new LazneSerije()).Index(3);

            var model = (PonavljajoceViewModel)view.Model!;
            Assert.AreEqual("Tabor", model.Prostor.Naziv);
            Assert.AreEqual(DateOnly.FromDateTime(DateTime.Today).AddDays(1), model.Serija.Od);
            Assert.IsNull(model.Predogled);
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(new LazneSerije()).Index(99));
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(new LazneSerije()).Preveri(new SerijaPodatki()));
        }

        [TestMethod]
        public async Task Test_Kontroler_Preveri()
        {
            var serije = new LazneSerije();
            var kontroler = Kontroler(serije);

            var view = (ViewResult)await kontroler.Preveri(Podatki());

            Assert.AreSame(LazneSerije.Predogled, ((PonavljajoceViewModel)view.Model!).Predogled);
            Assert.AreEqual("V redu.", kontroler.ViewData["Sporocilo"]);

            serije.Rezultat = new(IzidSerije.Neveljavno, "Preveč terminov.");
            var neveljaven = Kontroler(serije);
            await neveljaven.Preveri(Podatki());
            Assert.AreEqual("Preveč terminov.", neveljaven.ModelState[string.Empty]!.Errors.Single().ErrorMessage);

            serije.Rezultat = new(IzidSerije.NiNajden, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(serije).Preveri(Podatki()));

            var napaka = Kontroler(serije);
            napaka.ModelState.AddModelError("Serija.Dan", "Izberite dan v tednu.");
            Assert.IsNull(((PonavljajoceViewModel)((ViewResult)await napaka.Preveri(Podatki())).Model!).Predogled);
        }

        [TestMethod]
        public async Task Test_Kontroler_Ustvari()
        {
            var serije = new LazneSerije();
            var kontroler = Kontroler(serije);

            var preusmeritev = (RedirectToActionResult)await kontroler.Ustvari(Podatki());

            Assert.AreEqual("MojeRezervacije", preusmeritev.ActionName);
            Assert.AreEqual("Rezervacije", preusmeritev.ControllerName);
            Assert.AreEqual("V redu.", kontroler.TempData[RezervacijeController.KljucSporocila]);
            Assert.AreEqual("ana", serije.Uporabnik);

            serije.Rezultat = new(IzidSerije.NiProstih, PonavljajoceService.NiProstih, LazneSerije.Predogled);
            var zaseden = Kontroler(serije);
            Assert.IsInstanceOfType<ViewResult>(await zaseden.Ustvari(Podatki()));
            Assert.AreEqual(PonavljajoceService.NiProstih, zaseden.ModelState[string.Empty]!.Errors.Single().ErrorMessage);

            var napaka = Kontroler(serije);
            napaka.ModelState.AddModelError("Serija.Od", "Izberite začetni datum.");
            Assert.IsInstanceOfType<ViewResult>(await napaka.Ustvari(Podatki()));
        }

        private static PonavljajoceApiController Api(LazneSerije serije) => new(serije)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        [TestMethod]
        public async Task Test_Api()
        {
            var serije = new LazneSerije();

            Assert.AreSame(LazneSerije.Predogled, ((OkObjectResult)(await Api(serije).Preveri(Podatki())).Result!).Value);
            var created = (CreatedResult)(await Api(serije).Ustvari(Podatki())).Result!;
            var dto = (SerijaDto)created.Value!;
            Assert.AreEqual("serija-1", dto.Serija);
            CollectionAssert.AreEqual(new[] { 11 }, dto.Rezervacije.ToArray());
            Assert.AreEqual("Zaseden.", dto.Preskoceni.Single().Razlog);
            Assert.AreEqual(20m, dto.SkupnaCena);

            foreach (var (izid, status) in new[] { (IzidSerije.NiNajden, 404), (IzidSerije.NiProstih, 409), (IzidSerije.Neveljavno, 400) })
            {
                serije.Rezultat = new(izid, "Napaka.");
                Assert.AreEqual(status, ((ObjectResult)(await Api(serije).Ustvari(Podatki())).Result!).StatusCode);
                Assert.AreEqual(status, ((ObjectResult)(await Api(serije).Preveri(Podatki())).Result!).StatusCode);
            }
        }
    }
}
