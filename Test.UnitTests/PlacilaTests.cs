using System.ComponentModel.DataAnnotations;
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
    // Spletno plačilo rezervacij (US-29).
    [TestClass]
    public sealed class PlacilaTests
    {
        // Torek, 15. 12. 2026 ob 20:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Termin = new(2026, 12, 17, 10, 0, 0);

        // ---------- Simuliran plačilni prehod ----------

        [TestMethod]
        [DataRow("4242 4242 4242 4242", true)]
        [DataRow("4242-4242-4242-4242", true)]
        [DataRow("5555555555554444", true)]
        [DataRow("4242 4242 4242 4241", false)]
        [DataRow("4242 4242 4242 424a", false)]
        [DataRow("4242 4242 42", false)]
        [DataRow("42424242424242424242", false)]
        [DataRow(null, false)]
        public void Test_JeVeljavna(string? stevilka, bool veljavna)
        {
            Assert.AreEqual(veljavna, SimuliranPlacilniPrehod.JeVeljavna(stevilka));
        }

        [TestMethod]
        public void Test_OcistiInOznaka()
        {
            Assert.AreEqual(string.Empty, SimuliranPlacilniPrehod.Ocisti(null));
            Assert.AreEqual("4242424242424242", SimuliranPlacilniPrehod.Ocisti("4242 4242-4242 4242"));
            Assert.AreEqual("Visa •••• 4242", SimuliranPlacilniPrehod.Oznaka("4242 4242 4242 4242"));
            Assert.AreEqual("Mastercard •••• 4444", SimuliranPlacilniPrehod.Oznaka("5555555555554444"));
            Assert.AreEqual("American Express •••• 0005", SimuliranPlacilniPrehod.Oznaka("378282246310005"));
            Assert.AreEqual("Kartica •••• 1117", SimuliranPlacilniPrehod.Oznaka("6011111111111117"));
        }

        [TestMethod]
        public void Test_JePoteklaInBremeni()
        {
            Assert.IsFalse(SimuliranPlacilniPrehod.JePotekla("12/26", Zdaj));
            Assert.IsTrue(SimuliranPlacilniPrehod.JePotekla("11/26", Zdaj));
            Assert.IsNull(SimuliranPlacilniPrehod.Bremeni(SimuliranPlacilniPrehod.UspesnaKartica));
            Assert.AreEqual("Banka je zavrnila kartico.", SimuliranPlacilniPrehod.Bremeni("4000000000000002"));
            Assert.AreEqual("Na kartici ni dovolj sredstev.", SimuliranPlacilniPrehod.Bremeni(SimuliranPlacilniPrehod.BrezSredstevKartica));
        }

        // ---------- Modeli ----------

        private static PlaciloZahteva Zahteva(int rezervacijaId, string kartica = SimuliranPlacilniPrehod.UspesnaKartica, string veljavnost = "12/28") =>
            new() { RezervacijaId = rezervacijaId, StevilkaKartice = kartica, Imetnik = "Ana Novak", Veljavnost = veljavnost, Cvc = "123" };

        private static List<ValidationResult> Napake(PlaciloZahteva z)
        {
            var napake = new List<ValidationResult>();
            Validator.TryValidateObject(z, new ValidationContext(z), napake, validateAllProperties: true);
            return napake;
        }

        [TestMethod]
        public void Test_PlaciloZahteva_Validacija()
        {
            Assert.IsEmpty(Napake(Zahteva(1)));
            Assert.AreEqual("Številka kartice ni veljavna.", Napake(Zahteva(1, "1234 5678 9012 3456")).Single().ErrorMessage);
            Assert.AreEqual("Veljavnost vnesite v obliki MM/LL.", Napake(Zahteva(1, veljavnost: "13/28")).Single().ErrorMessage);

            var z = Zahteva(1);
            z.Cvc = "12";
            Assert.AreEqual("Varnostna koda (CVC) ima 3 števke.", Napake(z).Single().ErrorMessage);

            var prazna = Napake(new PlaciloZahteva { StevilkaKartice = "   " });
            CollectionAssert.AreEquivalent(
                new[] { "Izberite rezervacijo.", "Številka kartice je obvezna.", "Ime imetnika kartice je obvezno.", "Veljavnost kartice je obvezna.", "Varnostna koda je obvezna." },
                prazna.Select(n => n.ErrorMessage).ToArray());
        }

        [TestMethod]
        public void Test_StatusInDto()
        {
            Assert.AreEqual("Plačano", StatusPlacila.Uspesno.Opis());
            Assert.AreEqual("Zavrnjeno", StatusPlacila.Zavrnjeno.Opis());
            Assert.AreEqual("Vrnjeno", StatusPlacila.Vrnjeno.Opis());

            var dto = PlaciloDto.Iz(new Placilo { Id = 3, RezervacijaId = 12, Znesek = 80m, Status = StatusPlacila.Uspesno, Kartica = "Visa •••• 4242", Referenca = "PL-1", Ustvarjeno = Zdaj });
            Assert.AreEqual(new PlaciloDto(3, 12, 80m, StatusPlacila.Uspesno, "Plačano", "Visa •••• 4242", "PL-1", null, Zdaj), dto);
        }

        // ---------- Servis ----------

        private static PlacilaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static Rezervacija Rezervacija(TestnaBaza baza, string uporabnik = "ana", StatusRezervacije status = StatusRezervacije.NeObdelana,
            DateTime? zacetek = null, decimal cena = 80m)
        {
            var prostor = baza.Kontekst.SportniProstori.FirstOrDefault() ?? baza.Dodaj("Športna dvorana Lent", cena: 80m);
            var r = new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = uporabnik,
                Zacetek = zacetek ?? Termin,
                Konec = (zacetek ?? Termin).AddHours(1),
                Status = status,
                Cena = cena
            };
            baza.Kontekst.Rezervacije.Add(r);
            baza.Kontekst.SaveChanges();
            return r;
        }

        private static void Uporabnik(TestnaBaza baza)
        {
            baza.Kontekst.Users.Add(new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana" });
            baza.Kontekst.SaveChanges();
        }

        [TestMethod]
        public async Task Test_Pripravi()
        {
            using var baza = new TestnaBaza();
            var odprta = Rezervacija(baza);
            var potrjena = Rezervacija(baza, status: StatusRezervacije.Potrjena);
            var preklicana = Rezervacija(baza, status: StatusRezervacije.Preklicana);
            var pretekla = Rezervacija(baza, zacetek: Zdaj.AddHours(-1));
            var brezplacna = Rezervacija(baza, cena: 0);
            var tuja = Rezervacija(baza, "luka");
            var service = Service(baza);

            var ok = await service.PripraviAsync(odprta.Id, "ana");
            Assert.AreEqual(IzidPlacila.Uspeh, ok.Izid);
            Assert.AreEqual("Za plačilo: 80 €.", ok.Sporocilo);
            Assert.AreEqual("Športna dvorana Lent", ok.Rezervacija!.SportniProstor!.Naziv);
            Assert.AreEqual(IzidPlacila.Uspeh, (await service.PripraviAsync(potrjena.Id, "ana")).Izid);
            Assert.AreEqual("Plačati je mogoče samo aktivno (oddano ali potrjeno) rezervacijo.", (await service.PripraviAsync(preklicana.Id, "ana")).Sporocilo);
            Assert.AreEqual("Termin je že minil, zato rezervacije ni več mogoče plačati.", (await service.PripraviAsync(pretekla.Id, "ana")).Sporocilo);
            Assert.AreEqual("Rezervacija je brezplačna, zato plačilo ni potrebno.", (await service.PripraviAsync(brezplacna.Id, "ana")).Sporocilo);
            Assert.AreEqual(IzidPlacila.NiNajdena, (await service.PripraviAsync(tuja.Id, "ana")).Izid);
            Assert.AreEqual(PlacilaService.NeobstojecaRezervacija, (await service.PripraviAsync(999, "ana")).Sporocilo);
        }

        [TestMethod]
        public async Task Test_Placaj_Uspesno()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            var r = Rezervacija(baza);

            var rezultat = await Service(baza).PlacajAsync(Zahteva(r.Id), "ana");

            Assert.AreEqual(IzidPlacila.Uspeh, rezultat.Izid);
            var placilo = baza.Kontekst.Placila.Single();
            Assert.AreEqual(StatusPlacila.Uspesno, placilo.Status);
            Assert.AreEqual(80m, placilo.Znesek);
            Assert.AreEqual("Visa •••• 4242", placilo.Kartica);
            Assert.AreEqual(r.Id, placilo.RezervacijaId);
            Assert.AreEqual("ana", placilo.UporabnikId);
            Assert.AreEqual(Zdaj, placilo.Ustvarjeno);
            Assert.IsNull(placilo.Napaka);
            StringAssert.Matches(placilo.Referenca, new System.Text.RegularExpressions.Regex("^PL-[0-9A-F]{10}$"));
            Assert.AreEqual($"Plačilo 80 € za rezervacijo #{r.Id} je uspelo (referenca {placilo.Referenca}). Potrdilo smo poslali na vašo e-pošto.", rezultat.Sporocilo);

            // Potrdilo o plačilu po e-pošti; številke kartice nikjer ne shranimo.
            var eposta = baza.Kontekst.EPostnaSporocila.Single();
            Assert.AreEqual($"Potrdilo o plačilu rezervacije #{r.Id} – Športna dvorana Lent", eposta.Zadeva);
            StringAssert.Contains(eposta.Besedilo, "prejeli smo vaše plačilo v znesku 80 €");
            StringAssert.Contains(eposta.Besedilo, $"Plačilo: plačano s kartico Visa •••• 4242 dne 15. 12. 2026 (referenca {placilo.Referenca}).");
            Assert.IsFalse(eposta.Besedilo.Contains("4242 4242"));

            var znova = await Service(baza).PlacajAsync(Zahteva(r.Id), "ana");
            Assert.AreEqual(IzidPlacila.ZePlacano, znova.Izid);
            Assert.AreEqual($"Rezervacija #{r.Id} je že plačana.", znova.Sporocilo);
        }

        [TestMethod]
        [DataRow(SimuliranPlacilniPrehod.ZavrnjenaKartica, "Banka je zavrnila kartico.")]
        [DataRow(SimuliranPlacilniPrehod.BrezSredstevKartica, "Na kartici ni dovolj sredstev.")]
        public async Task Test_Placaj_Zavrnjeno(string kartica, string napaka)
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            var r = Rezervacija(baza);

            var rezultat = await Service(baza).PlacajAsync(Zahteva(r.Id, kartica), "ana");

            Assert.AreEqual(IzidPlacila.Zavrnjeno, rezultat.Izid);
            Assert.AreEqual($"Plačilo ni uspelo: {napaka} Znesek ni bil bremenjen. Poskusite z drugo kartico.", rezultat.Sporocilo);
            var placilo = baza.Kontekst.Placila.Single();
            Assert.AreEqual(StatusPlacila.Zavrnjeno, placilo.Status);
            Assert.AreEqual(napaka, placilo.Napaka);
            Assert.AreEqual(rezultat.Placilo!.Id, placilo.Id);
            Assert.AreEqual(0, baza.Kontekst.EPostnaSporocila.Count());

            // Po zavrnitvi je mogoče plačati z drugo kartico.
            Assert.AreEqual(IzidPlacila.Uspeh, (await Service(baza).PlacajAsync(Zahteva(r.Id), "ana")).Izid);
        }

        [TestMethod]
        public async Task Test_Placaj_PoteklaKarticaInNeveljavnaRezervacija()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza);
            var preklicana = Rezervacija(baza, status: StatusRezervacije.Preklicana);

            var potekla = await Service(baza).PlacajAsync(Zahteva(r.Id, veljavnost: "11/26"), "ana");
            var neveljavna = await Service(baza).PlacajAsync(Zahteva(preklicana.Id), "ana");

            Assert.AreEqual(IzidPlacila.Neveljavno, potekla.Izid);
            Assert.AreEqual("Kartica je potekla (veljala je do 11/26). Preverite datum veljavnosti ali uporabite drugo kartico.", potekla.Sporocilo);
            Assert.AreEqual(IzidPlacila.Neveljavno, neveljavna.Izid);
            Assert.AreEqual(0, baza.Kontekst.Placila.Count());
        }

        [TestMethod]
        public async Task Test_Placaj_BrezZahteve()
        {
            using var baza = new TestnaBaza();

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Service(baza).PlacajAsync(null!, "ana"));
        }

        [TestMethod]
        public async Task Test_Placaj_BrezEPostnegaNaslova()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza);

            var rezultat = await Service(baza).PlacajAsync(Zahteva(r.Id), "ana");

            Assert.AreEqual(IzidPlacila.Uspeh, rezultat.Izid);
            Assert.AreEqual(0, baza.Kontekst.EPostnaSporocila.Count());
        }

        [TestMethod]
        public async Task Test_Moja_InPlacaneVMojihRezervacijah()
        {
            using var baza = new TestnaBaza();
            var prva = Rezervacija(baza);
            var druga = Rezervacija(baza, zacetek: Termin.AddHours(2));
            var tuja = Rezervacija(baza, "luka", zacetek: Termin.AddHours(4));
            await Service(baza).PlacajAsync(Zahteva(prva.Id, SimuliranPlacilniPrehod.ZavrnjenaKartica), "ana");
            await Service(baza).PlacajAsync(Zahteva(prva.Id), "ana");
            await Service(baza).PlacajAsync(Zahteva(tuja.Id), "luka");

            var moja = await Service(baza).MojaAsync("ana");
            var moje = await new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj)).PridobiMojeRezervacijeAsync("ana");

            Assert.HasCount(2, moja);
            Assert.AreEqual(StatusPlacila.Uspesno, moja[0].Status);
            Assert.AreEqual(StatusPlacila.Zavrnjeno, moja[1].Status);
            CollectionAssert.AreEquivalent(new[] { prva.Id }, moje.Placane.ToArray());
            Assert.IsFalse(moje.Placane.Contains(druga.Id));
        }

        [TestMethod]
        public async Task Test_PlaciloOstaneBrezRezervacije()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza);
            await Service(baza).PlacajAsync(Zahteva(r.Id), "ana");

            baza.Kontekst.Rezervacije.Remove(r);
            await baza.Kontekst.SaveChangesAsync();
            baza.Kontekst.ChangeTracker.Clear();

            Assert.IsNull(baza.Kontekst.Placila.Single().RezervacijaId);
        }

        // ---------- E-pošta s podatkom o plačilu ----------

        [TestMethod]
        public async Task Test_EPosta_NavajaPlaciloInVracilo()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            var r = Rezervacija(baza);
            await Service(baza).PlacajAsync(Zahteva(r.Id), "ana");
            var rezervacija = baza.Kontekst.Rezervacije.Single();

            await EPostaBesedila.DodajAsync(baza.Kontekst, rezervacija, VrstaObvestila.Potrjena, Zdaj);
            await baza.Kontekst.SaveChangesAsync();

            var potrdilo = baza.Kontekst.EPostnaSporocila.Single(e => e.Zadeva.StartsWith("Potrdilo rezervacije"));
            StringAssert.Contains(potrdilo.Besedilo, "Plačilo: plačano s kartico Visa •••• 4242");

            var vrnjeno = new Placilo { Znesek = 80m, Status = StatusPlacila.Vrnjeno, Kartica = "Visa •••• 4242", Referenca = "PL-1" };
            StringAssert.Contains(EPostaBesedila.Ustvari(rezervacija, VrstaObvestila.Preklicana, "a@b.si", "Ana", Zdaj, vrnjeno).Besedilo,
                "Plačilo: plačilo 80 € je bilo vrnjeno na kartico Visa •••• 4242 (referenca PL-1).");
            var zavrnjeno = new Placilo { Status = StatusPlacila.Zavrnjeno };
            StringAssert.Contains(EPostaBesedila.Ustvari(rezervacija, VrstaObvestila.Oddana, "a@b.si", "Ana", Zdaj, zavrnjeno).Besedilo,
                "Plačilo: še ni plačano");
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaPlacila : IPlacilaService
        {
            public static readonly Rezervacija R = new() { Id = 12, Cena = 80m, SportniProstor = new SportniProstor { Naziv = "Lent" } };

            public RezultatPlacila Priprava { get; set; } = new(IzidPlacila.Uspeh, "Za plačilo: 80 €.", R);
            public RezultatPlacila Rezultat { get; set; } = new(IzidPlacila.Uspeh, "Plačilo je uspelo.", R,
                new Placilo { Id = 3, RezervacijaId = 12, Znesek = 80m, Kartica = "Visa •••• 4242", Referenca = "PL-1" });
            public string? Uporabnik { get; private set; }
            public bool PlacajKlican { get; private set; }

            public Task<RezultatPlacila> PripraviAsync(int rezervacijaId, string uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Priprava);
            }

            public Task<RezultatPlacila> PlacajAsync(PlaciloZahteva zahteva, string uporabnikId)
            {
                Uporabnik = uporabnikId;
                PlacajKlican = true;
                return Task.FromResult(Rezultat);
            }

            public Task<IReadOnlyList<Placilo>> MojaAsync(string uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult<IReadOnlyList<Placilo>>([Rezultat.Placilo!]);
            }
        }

        private static HttpContext Http(string? id = "ana") => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(id is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
        };

        private static PlacilaController Kontroler(LaznaPlacila placila, string? id = "ana")
        {
            var http = Http(id);
            return new PlacilaController(placila)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoZaPrijavljene()
        {
            Assert.IsNotNull(typeof(PlacilaController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(PlacilaApiController).GetCustomAttribute<AuthorizeAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var placila = new LaznaPlacila();

            var model = (IReadOnlyList<Placilo>)((ViewResult)await Kontroler(placila).Index()).Model!;

            Assert.AreEqual("PL-1", model.Single().Referenca);
            Assert.AreEqual("ana", placila.Uporabnik);
        }

        [TestMethod]
        public async Task Test_Kontroler_PlacajObrazec()
        {
            var view = (ViewResult)await Kontroler(new LaznaPlacila()).Placaj(12);

            var model = (PlaciloViewModel)view.Model!;
            Assert.AreEqual("Placaj", view.ViewName);
            Assert.AreEqual(12, model.Rezervacija.Id);
            Assert.AreEqual(12, model.Zahteva.RezervacijaId);
        }

        [TestMethod]
        public async Task Test_Kontroler_PlacajObrazecNeuspesno()
        {
            var placila = new LaznaPlacila { Priprava = new(IzidPlacila.NiNajdena, "Ni.") };
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(placila).Placaj(12));

            placila.Priprava = new(IzidPlacila.ZePlacano, "Že plačano.");
            var kontroler = Kontroler(placila);
            var preusmeritev = (RedirectToActionResult)await kontroler.Placaj(12);
            Assert.AreEqual("MojeRezervacije", preusmeritev.ActionName);
            Assert.AreEqual("Rezervacije", preusmeritev.ControllerName);
            Assert.AreEqual("Že plačano.", kontroler.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Kontroler_PlacajUspesno()
        {
            var placila = new LaznaPlacila();
            var kontroler = Kontroler(placila);

            var preusmeritev = (RedirectToActionResult)await kontroler.Placaj(Zahteva(12));

            Assert.AreEqual("MojeRezervacije", preusmeritev.ActionName);
            Assert.AreEqual("Plačilo je uspelo.", kontroler.TempData[RezervacijeController.KljucSporocila]);
        }

        [TestMethod]
        [DataRow(IzidPlacila.Zavrnjeno)]
        [DataRow(IzidPlacila.Neveljavno)]
        public async Task Test_Kontroler_PlacajZNapako(IzidPlacila izid)
        {
            var placila = new LaznaPlacila { Rezultat = new(izid, "Plačilo ni uspelo.") };
            var kontroler = Kontroler(placila);
            var zahteva = Zahteva(12);
            kontroler.ModelState.SetModelValue("Zahteva.StevilkaKartice", zahteva.StevilkaKartice, zahteva.StevilkaKartice);
            kontroler.ModelState.MarkFieldValid("Zahteva.StevilkaKartice");

            var view = (ViewResult)await kontroler.Placaj(zahteva);

            Assert.AreEqual("Plačilo ni uspelo.", kontroler.ModelState[string.Empty]!.Errors.Single().ErrorMessage);
            // Številke kartice in CVC ne vrnemo v stran.
            var model = (PlaciloViewModel)view.Model!;
            Assert.AreEqual(string.Empty, model.Zahteva.StevilkaKartice);
            Assert.AreEqual(string.Empty, model.Zahteva.Cvc);
            Assert.AreEqual("Ana Novak", model.Zahteva.Imetnik);
            Assert.IsFalse(kontroler.ModelState.ContainsKey("Zahteva.StevilkaKartice"));
        }

        [TestMethod]
        public async Task Test_Kontroler_PlacajNeveljavenObrazec()
        {
            var placila = new LaznaPlacila();
            var kontroler = Kontroler(placila);
            kontroler.ModelState.AddModelError("Zahteva.Cvc", "Varnostna koda je obvezna.");

            var view = (ViewResult)await kontroler.Placaj(Zahteva(12));

            Assert.AreEqual("Placaj", view.ViewName);
            Assert.IsFalse(placila.PlacajKlican);
        }

        [TestMethod]
        public async Task Test_Kontroler_PlacajZePlacanoAliNeobstojece()
        {
            var placila = new LaznaPlacila { Rezultat = new(IzidPlacila.ZePlacano, "Že plačano.") };
            Assert.IsInstanceOfType<RedirectToActionResult>(await Kontroler(placila).Placaj(Zahteva(12)));

            placila.Rezultat = new(IzidPlacila.NiNajdena, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(placila, null).Placaj(Zahteva(12)));
            Assert.AreEqual(string.Empty, placila.Uporabnik);
        }

        private static PlacilaApiController Api(LaznaPlacila placila, string? id = "ana") => new(placila)
        {
            ControllerContext = new ControllerContext { HttpContext = Http(id) }
        };

        [TestMethod]
        public async Task Test_Api_MojaInPlacaj()
        {
            var placila = new LaznaPlacila();

            var moja = (IReadOnlyList<PlaciloDto>)((OkObjectResult)(await Api(placila).Moja()).Result!).Value!;
            var created = (CreatedResult)(await Api(placila).Placaj(Zahteva(12))).Result!;

            Assert.AreEqual("PL-1", moja.Single().Referenca);
            Assert.AreEqual("/api/placila/3", created.Location);
            Assert.AreEqual(80m, ((PlaciloDto)created.Value!).Znesek);
        }

        [TestMethod]
        [DataRow(IzidPlacila.ZePlacano, 409)]
        [DataRow(IzidPlacila.NiNajdena, 404)]
        [DataRow(IzidPlacila.Neveljavno, 400)]
        public async Task Test_Api_PlacajNeuspesno(IzidPlacila izid, int status)
        {
            var placila = new LaznaPlacila { Rezultat = new(izid, "Napaka plačila.") };

            var objekt = (ObjectResult)(await Api(placila, null).Placaj(Zahteva(12))).Result!;

            Assert.AreEqual(status, objekt.StatusCode);
            var napaka = (ProblemDetails)objekt.Value!;
            Assert.AreEqual("Napaka plačila.", napaka.Title);
            Assert.IsFalse(napaka.Extensions.ContainsKey("placiloId"));
        }

        [TestMethod]
        public async Task Test_Api_KarticaZavrnjena402()
        {
            var placila = new LaznaPlacila { Rezultat = new(IzidPlacila.Zavrnjeno, "Plačilo ni uspelo.", LaznaPlacila.R, new Placilo { Id = 7 }) };

            var objekt = (ObjectResult)(await Api(placila).Placaj(Zahteva(12))).Result!;

            Assert.AreEqual(402, objekt.StatusCode);
            Assert.AreEqual(7, ((ProblemDetails)objekt.Value!).Extensions["placiloId"]);
        }
    }
}
