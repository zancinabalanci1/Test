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
    // Vračilo denarja (US-31): pravila, servis, kontrolerja.
    [TestClass]
    public sealed class VracilaTests
    {
        // Torek, 15. 12. 2026 ob 20:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Termin = new(2026, 12, 20, 10, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        // ---------- Pravila ----------

        private static Rezervacija R(StatusRezervacije status, DateTime? preklicano = null) =>
            new() { Status = status, Zacetek = Termin, Preklicano = preklicano };

        [TestMethod]
        public void Test_Pravila()
        {
            var placilo = new Placilo { Znesek = 55.5m };

            Assert.AreEqual((55.5m, "100 % – rezervacijo je zavrnil upravljalec."), PravilaVracila.Izracunaj(placilo, R(StatusRezervacije.Zavrnjena)));
            Assert.AreEqual((55.5m, "100 % – preklic vsaj 24 ur pred začetkom."), PravilaVracila.Izracunaj(placilo, R(StatusRezervacije.Preklicana)));
            Assert.AreEqual(55.5m, PravilaVracila.Izracunaj(placilo, R(StatusRezervacije.Preklicana, Termin.AddHours(-24))).Znesek);
            Assert.AreEqual((27.75m, "50 % – preklic manj kot 24 ur pred začetkom."),
                PravilaVracila.Izracunaj(placilo, R(StatusRezervacije.Preklicana, Termin.AddHours(-23))));
            Assert.AreEqual((null, "Vračilo je mogoče le za preklicano ali zavrnjeno rezervacijo."), PravilaVracila.Izracunaj(placilo, R(StatusRezervacije.Potrjena)));
            Assert.IsNull(PravilaVracila.Izracunaj(placilo, R(StatusRezervacije.NeObdelana)).Znesek);
            Assert.AreEqual((null, "Rezervacija plačila ne obstaja več, zato vračila ni mogoče preveriti."), PravilaVracila.Izracunaj(placilo, null));
        }

        [TestMethod]
        public void Test_StatusInDto()
        {
            Assert.AreEqual("Izvedeno", StatusVracila.Izvedeno.Opis());
            Assert.AreEqual("Neuspešno", StatusVracila.Neuspesno.Opis());

            var vracilo = new Vracilo { Id = 2, PlaciloId = 3, Znesek = 40m, Status = StatusVracila.Izvedeno, Pravilo = "100 %", Ustvarjeno = Zdaj };
            Assert.AreEqual(new VraciloDto(2, 3, 40m, StatusVracila.Izvedeno, "Izvedeno", "100 %", null, Zdaj), VraciloDto.Iz(vracilo));

            var p = new PlaciloZaUpravljalca(3, 12, "Lent", "ana@demo.si", Termin, StatusRezervacije.Preklicana, 80m, StatusPlacila.Uspesno,
                "Visa •••• 4242", "PL-1", Zdaj, 80m, "100 %", true, null);
            var dto = PlaciloZaUpravljalcaDto.Iz(p);
            Assert.AreEqual("Preklicana", dto.StatusRezervacije);
            Assert.AreEqual("Plačano", dto.StatusOpis);
            Assert.IsNull(dto.ZadnjeVracilo);
            var zVracilom = PlaciloZaUpravljalcaDto.Iz(p with { StatusRezervacije = null, ZadnjeVracilo = vracilo });
            Assert.IsNull(zVracilom.StatusRezervacije);
            Assert.AreEqual(2, zVracilom.ZadnjeVracilo!.Id);
        }

        // ---------- Servis ----------

        private static VracilaService Service(TestnaBaza baza, DateTime? cas = null) => new(baza.Kontekst, new FiksniCas(cas ?? Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, string naziv, string upravljalec)
        {
            var prostor = baza.Dodaj(naziv);
            prostor.UpravljalecId = upravljalec;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static Placilo Placilo(TestnaBaza baza, SportniProstor prostor, StatusRezervacije status,
            StatusPlacila placilo = StatusPlacila.Uspesno, DateTime? placano = null, DateTime? preklicano = null, string uporabnik = "ana")
        {
            var r = new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = uporabnik,
                Zacetek = Termin,
                Konec = Termin.AddHours(1),
                Status = status,
                Cena = 80m,
                Preklicano = preklicano
            };
            var p = new Placilo
            {
                Rezervacija = r,
                UporabnikId = uporabnik,
                Znesek = 80m,
                Status = placilo,
                Kartica = "Visa •••• 4242",
                Referenca = "PL-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
                Ustvarjeno = placano ?? Zdaj.AddDays(-1)
            };
            baza.Kontekst.Placila.Add(p);
            baza.Kontekst.SaveChanges();
            return p;
        }

        private static void Uporabnik(TestnaBaza baza)
        {
            baza.Kontekst.Users.Add(new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana" });
            baza.Kontekst.SaveChanges();
        }

        [TestMethod]
        public async Task Test_Placila_ZaUpravljalcaInAdministratorja()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            var lent = Prostor(baza, "Lent", "marko");
            var tezno = Prostor(baza, "Tezno", "luka");
            var preklicano = Placilo(baza, lent, StatusRezervacije.Preklicana, placano: Zdaj.AddDays(-2));
            var aktivno = Placilo(baza, lent, StatusRezervacije.Potrjena, placano: Zdaj.AddDays(-1), uporabnik: "neznan");
            Placilo(baza, lent, StatusRezervacije.Potrjena, StatusPlacila.Zavrnjeno);
            var tuje = Placilo(baza, tezno, StatusRezervacije.Zavrnjena);
            var vrnjeno = Placilo(baza, lent, StatusRezervacije.Zavrnjena, StatusPlacila.Vrnjeno, placano: Zdaj.AddDays(-3));
            baza.Kontekst.Vracila.AddRange(
                new Vracilo { Placilo = vrnjeno, Znesek = 80m, Pravilo = "starejše", IzvedelId = "marko", Status = StatusVracila.Neuspesno },
                new Vracilo { Placilo = vrnjeno, Znesek = 80m, Pravilo = "novejše", IzvedelId = "marko" });
            baza.Kontekst.SaveChanges();

            var markova = await Service(baza).PlacilaAsync(Marko);
            var vsa = await Service(baza).PlacilaAsync(Admin);

            CollectionAssert.AreEqual(new[] { aktivno.Id, preklicano.Id, vrnjeno.Id }, markova.Select(p => p.PlaciloId).ToArray());
            Assert.HasCount(4, vsa);
            Assert.IsTrue(vsa.Any(p => p.PlaciloId == tuje.Id && p.Prostor == "Tezno"));

            var p1 = markova.Single(p => p.PlaciloId == preklicano.Id);
            Assert.IsTrue(p1.LahkoVrne);
            Assert.AreEqual(80m, p1.ZnesekVracila);
            Assert.AreEqual("ana@demo.si", p1.Uporabnik);
            Assert.AreEqual(StatusRezervacije.Preklicana, p1.StatusRezervacije);
            Assert.IsNull(p1.ZadnjeVracilo);

            var p2 = markova.Single(p => p.PlaciloId == aktivno.Id);
            Assert.IsFalse(p2.LahkoVrne);
            Assert.AreEqual("Vračilo je mogoče le za preklicano ali zavrnjeno rezervacijo.", p2.Pravilo);
            Assert.AreEqual("neznan", p2.Uporabnik);

            var p3 = markova.Single(p => p.PlaciloId == vrnjeno.Id);
            Assert.IsFalse(p3.LahkoVrne);
            Assert.AreEqual("Denar je že vrnjen.", p3.Pravilo);
            Assert.AreEqual("novejše", p3.ZadnjeVracilo!.Pravilo);
        }

        [TestMethod]
        public async Task Test_Vrni_Uspesno()
        {
            using var baza = new TestnaBaza();
            Uporabnik(baza);
            var lent = Prostor(baza, "Lent", "marko");
            var placilo = Placilo(baza, lent, StatusRezervacije.Preklicana, preklicano: Termin.AddHours(-2));

            var rezultat = await Service(baza).VrniAsync(placilo.Id, Marko);

            Assert.AreEqual(IzidVracila.Uspeh, rezultat.Izid);
            Assert.AreEqual($"Vračilo 40 € za plačilo {placilo.Referenca} je izvedeno (50 % – preklic manj kot 24 ur pred začetkom.) Uporabnik je obveščen po e-pošti.", rezultat.Sporocilo);
            var vracilo = baza.Kontekst.Vracila.Single();
            Assert.AreEqual(StatusVracila.Izvedeno, vracilo.Status);
            Assert.AreEqual(40m, vracilo.Znesek);
            Assert.AreEqual("marko", vracilo.IzvedelId);
            Assert.AreEqual(Zdaj, vracilo.Ustvarjeno);
            Assert.AreEqual(StatusPlacila.Vrnjeno, baza.Kontekst.Placila.Single().Status);

            var eposta = baza.Kontekst.EPostnaSporocila.Single();
            Assert.AreEqual($"Vračilo denarja za rezervacijo #{placilo.RezervacijaId} – Lent", eposta.Zadeva);
            StringAssert.Contains(eposta.Besedilo, "na vašo kartico smo vrnili 40 € od plačanih 80 € (50 % – preklic manj kot 24 ur pred začetkom.)");
            StringAssert.Contains(eposta.Besedilo, "Plačilo: plačilo 80 € je bilo vrnjeno na kartico Visa •••• 4242");

            var znova = await Service(baza).VrniAsync(placilo.Id, Marko);
            Assert.AreEqual(IzidVracila.ZeVrnjeno, znova.Izid);
            Assert.AreEqual($"Denar za plačilo {placilo.Referenca} je že vrnjen.", znova.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Vrni_AdministratorBrezEPoste()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza, "Lent", "marko");
            var placilo = Placilo(baza, lent, StatusRezervacije.Zavrnjena);

            var rezultat = await Service(baza).VrniAsync(placilo.Id, Admin);

            Assert.AreEqual(IzidVracila.Uspeh, rezultat.Izid);
            Assert.AreEqual(80m, rezultat.Vracilo!.Znesek);
            Assert.AreEqual(0, baza.Kontekst.EPostnaSporocila.Count());
        }

        [TestMethod]
        public async Task Test_Vrni_Neuspesno()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza, "Lent", "marko");
            var placilo = Placilo(baza, lent, StatusRezervacije.Zavrnjena, placano: Zdaj.AddDays(-181));

            var rezultat = await Service(baza).VrniAsync(placilo.Id, Marko);

            Assert.AreEqual(IzidVracila.Neuspesno, rezultat.Izid);
            Assert.AreEqual("Vračilo ni uspelo: Plačilo je starejše od 180 dni, zato ga ni mogoče vrniti na kartico.", rezultat.Sporocilo);
            var vracilo = baza.Kontekst.Vracila.Single();
            Assert.AreEqual(StatusVracila.Neuspesno, vracilo.Status);
            Assert.IsNotNull(vracilo.Napaka);
            Assert.AreEqual(StatusPlacila.Uspesno, baza.Kontekst.Placila.Single().Status);
        }

        [TestMethod]
        public async Task Test_Vrni_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza, "Lent", "marko");
            var aktivno = Placilo(baza, lent, StatusRezervacije.Potrjena);
            var zavrnjenoPlacilo = Placilo(baza, lent, StatusRezervacije.Preklicana, StatusPlacila.Zavrnjeno);
            var brezRezervacije = new Placilo { UporabnikId = "ana", Znesek = 80m, Kartica = "Visa •••• 4242", Referenca = "PL-X" };
            baza.Kontekst.Placila.Add(brezRezervacije);
            baza.Kontekst.SaveChanges();
            var service = Service(baza);

            var neupraviceno = await service.VrniAsync(aktivno.Id, Marko);
            Assert.AreEqual(IzidVracila.NiUpraviceno, neupraviceno.Izid);
            Assert.AreEqual("Vračilo je mogoče le za preklicano ali zavrnjeno rezervacijo.", neupraviceno.Sporocilo);

            var tuje = await service.VrniAsync(aktivno.Id, Luka);
            Assert.AreEqual(IzidVracila.Prepovedano, tuje.Izid);
            Assert.AreEqual("Plačilo je za prostor, ki ga upravlja drug upravljalec.", tuje.Sporocilo);

            Assert.AreEqual(IzidVracila.NiNajdeno, (await service.VrniAsync(zavrnjenoPlacilo.Id, Marko)).Izid);
            Assert.AreEqual(VracilaService.NeobstojecePlacilo, (await service.VrniAsync(999, Marko)).Sporocilo);
            Assert.AreEqual(IzidVracila.Prepovedano, (await service.VrniAsync(brezRezervacije.Id, Marko)).Izid);
            Assert.AreEqual(IzidVracila.NiUpraviceno, (await service.VrniAsync(brezRezervacije.Id, Admin)).Izid);
            Assert.AreEqual(0, baza.Kontekst.Vracila.Count());
        }

        [TestMethod]
        public async Task Test_PreklicZapiseCas()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var rezervacije = new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj));
            var r = (await rezervacije.UstvariAsync(lent.Id, Termin, "ana")).Rezervacija!;

            await rezervacije.PrekliciAsync(r.Id, "ana");

            Assert.AreEqual(Zdaj, baza.Kontekst.Rezervacije.Single().Preklicano);
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaVracila : IVracilaService
        {
            public RezultatVracila Rezultat { get; set; } = new(IzidVracila.Uspeh, "Vračilo je izvedeno.",
                new Vracilo { Id = 2, PlaciloId = 3, Znesek = 80m, Pravilo = "100 %" });
            public (int PlaciloId, Izvajalec Kdo)? Prejeto { get; private set; }

            public Task<IReadOnlyList<PlaciloZaUpravljalca>> PlacilaAsync(Izvajalec kdo) =>
                Task.FromResult<IReadOnlyList<PlaciloZaUpravljalca>>(
                [
                    new PlaciloZaUpravljalca(3, 12, "Lent", "ana@demo.si", Termin, StatusRezervacije.Preklicana, 80m, StatusPlacila.Uspesno,
                        "Visa •••• 4242", "PL-1", Zdaj, 80m, "100 %", true, null)
                ]);

            public Task<RezultatVracila> VrniAsync(int placiloId, Izvajalec kdo)
            {
                Prejeto = (placiloId, kdo);
                return Task.FromResult(Rezultat);
            }
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
        };

        private static VracilaController Kontroler(LaznaVracila vracila)
        {
            var http = Http();
            return new VracilaController(vracila)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator", typeof(VracilaController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
            Assert.AreEqual("Upravljalec,Administrator", typeof(VracilaApiController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var model = (IReadOnlyList<PlaciloZaUpravljalca>)((ViewResult)await Kontroler(new LaznaVracila()).Index()).Model!;

            Assert.AreEqual("PL-1", model.Single().Referenca);
        }

        [TestMethod]
        public async Task Test_Kontroler_Vrni()
        {
            var vracila = new LaznaVracila();
            var kontroler = Kontroler(vracila);

            var preusmeritev = (RedirectToActionResult)await kontroler.Vrni(3);

            Assert.AreEqual("Index", preusmeritev.ActionName);
            Assert.AreEqual("Vračilo je izvedeno.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual((3, Marko), vracila.Prejeto!.Value);

            vracila.Rezultat = new(IzidVracila.NiUpraviceno, "Ni upravičeno.");
            var napaka = Kontroler(vracila);
            Assert.IsInstanceOfType<RedirectToActionResult>(await napaka.Vrni(3));
            Assert.AreEqual("Ni upravičeno.", napaka.TempData[UporabnikiController.KljucNapake]);

            vracila.Rezultat = new(IzidVracila.NiNajdeno, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(vracila).Vrni(3));

            vracila.Rezultat = new(IzidVracila.Prepovedano, "Tuje.");
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(vracila).Vrni(3));
        }

        private static VracilaApiController Api(LaznaVracila vracila) => new(vracila)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        [TestMethod]
        public async Task Test_Api_PlacilaInVrni()
        {
            var vracila = new LaznaVracila();

            var placila = (IReadOnlyList<PlaciloZaUpravljalcaDto>)((OkObjectResult)(await Api(vracila).Placila()).Result!).Value!;
            var created = (CreatedResult)(await Api(vracila).Vrni(new VraciloZahteva { PlaciloId = 3 })).Result!;

            Assert.IsTrue(placila.Single().LahkoVrne);
            Assert.AreEqual("/api/vracila/2", created.Location);
            Assert.AreEqual(80m, ((VraciloDto)created.Value!).Znesek);
        }

        [TestMethod]
        [DataRow(IzidVracila.NiNajdeno, 404)]
        [DataRow(IzidVracila.Prepovedano, 403)]
        [DataRow(IzidVracila.ZeVrnjeno, 409)]
        [DataRow(IzidVracila.Neuspesno, 502)]
        [DataRow(IzidVracila.NiUpraviceno, 400)]
        public async Task Test_Api_VrniNeuspesno(IzidVracila izid, int status)
        {
            var vracila = new LaznaVracila { Rezultat = new(izid, "Napaka vračila.") };

            var objekt = (ObjectResult)(await Api(vracila).Vrni(new VraciloZahteva { PlaciloId = 3 })).Result!;

            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual("Napaka vračila.", ((ProblemDetails)objekt.Value!).Title);
        }
    }
}
