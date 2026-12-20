using System.Globalization;
using System.IO.Compression;
using System.Security.Claims;
using System.Xml.Linq;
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
    // Izvoz rezervacij v Excel (US-27).
    [TestClass]
    public sealed class IzvozTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly XNamespace S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static IzvozService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        // Prebere list iz .xlsx: vrstice z vrednostmi celic (besedilo ali število) in slogi.
        private static List<List<(string? Vrednost, string Slog)>> Preberi(byte[] datoteka, out ZipArchive zip)
        {
            zip = new ZipArchive(new MemoryStream(datoteka));
            var list = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            return list.Descendants(S + "row").Select(r => r.Elements(S + "c").Select(c =>
                ((string?)c.Element(S + "v") ?? c.Element(S + "is")?.Element(S + "t")?.Value, (string)c.Attribute("s")!)).ToList()).ToList();
        }

        private static List<List<(string? Vrednost, string Slog)>> Preberi(byte[] datoteka) => Preberi(datoteka, out _);

        // ---------- Zapis .xlsx ----------

        [TestMethod]
        public void Test_Stolpec()
        {
            Assert.AreEqual("A", XlsxZapis.Stolpec(0));
            Assert.AreEqual("Z", XlsxZapis.Stolpec(25));
            Assert.AreEqual("AA", XlsxZapis.Stolpec(26));
            Assert.AreEqual("AB", XlsxZapis.Stolpec(27));
        }

        [TestMethod]
        public void Test_Ustvari()
        {
            var datum = new DateTime(2026, 12, 17, 10, 30, 0);
            var datoteka = XlsxZapis.Ustvari("Rezervacije", ["Ime", "Datum", "Ura", "Cena", "Št.", "Prazno"],
                [[new("Ana & <Luka>"), new(datum.Date, SlogCelice.Datum), new(datum, SlogCelice.Ura), new(12.5m, SlogCelice.Znesek), new(7, SlogCelice.Stevilo), new(null)]],
                [10, 10, 10, 10, 10, 10]);

            var vrstice = Preberi(datoteka, out var zip);

            CollectionAssert.IsSubsetOf(new[] { "[Content_Types].xml", "_rels/.rels", "xl/workbook.xml", "xl/_rels/workbook.xml.rels", "xl/styles.xml", "xl/worksheets/sheet1.xml" },
                zip.Entries.Select(e => e.FullName).ToArray());
            Assert.AreEqual(("Ime", "1"), vrstice[0][0]);
            Assert.AreEqual(("Ana & <Luka>", "0"), vrstice[1][0]);
            Assert.AreEqual(datum.Date.ToOADate().ToString("R", CultureInfo.InvariantCulture), vrstice[1][1].Vrednost);
            Assert.AreEqual("2", vrstice[1][1].Slog);
            Assert.AreEqual(0.4375, double.Parse(vrstice[1][2].Vrednost!, CultureInfo.InvariantCulture));
            Assert.AreEqual(("12.5", "4"), vrstice[1][3]);
            Assert.AreEqual(("7", "6"), vrstice[1][4]);
            Assert.AreEqual((null, "0"), vrstice[1][5]);
            var list = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            Assert.AreEqual("A1:F2", (string)list.Descendants(S + "autoFilter").Single().Attribute("ref")!);
            var knjiga = XDocument.Load(zip.GetEntry("xl/workbook.xml")!.Open());
            Assert.AreEqual("Rezervacije", (string)knjiga.Descendants(S + "sheet").Single().Attribute("name")!);
        }

        // ---------- Servis ----------

        private static (SportniProstor Tabor, SportniProstor Lent) Pripravi(TestnaBaza baza)
        {
            var tabor = baza.Dodaj("Tabor");
            var lent = baza.Dodaj("Lent");
            var tuj = baza.Dodaj("Tuj");
            tabor.UpravljalecId = lent.UpravljalecId = "marko";
            tuj.UpravljalecId = "luka";
            baza.Kontekst.Users.Add(new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana", Priimek = "Novak" });
            var dan = new DateTime(2026, 12, 17, 10, 0, 0);
            baza.Kontekst.Rezervacije.AddRange(
                new Rezervacija { Id = 1, SportniProstorId = tabor.Id, UporabnikId = "ana", Zacetek = dan, Konec = dan.AddHours(2), Status = StatusRezervacije.Potrjena, Cena = 40m, Ustvarjeno = Zdaj },
                new Rezervacija { Id = 2, SportniProstorId = lent.Id, UporabnikId = RocniVnosService.ZunanjaStranka, Stranka = "ŠD Brezno", StrankaKontakt = "041", RocniVnos = true, Zacetek = dan.AddDays(1), Konec = dan.AddDays(1).AddHours(1), Status = StatusRezervacije.Potrjena, Cena = 20m, Ustvarjeno = Zdaj },
                new Rezervacija { Id = 3, SportniProstorId = tabor.Id, UporabnikId = "izbrisan", Serija = "s1", Zacetek = dan.AddDays(7), Konec = dan.AddDays(7).AddHours(1), Status = StatusRezervacije.NeObdelana, Cena = 20m, Ustvarjeno = Zdaj },
                new Rezervacija { Id = 4, SportniProstorId = tuj.Id, UporabnikId = "ana", Zacetek = dan, Konec = dan.AddHours(1), Status = StatusRezervacije.Potrjena, Cena = 20m, Ustvarjeno = Zdaj });
            baza.Kontekst.Placila.AddRange(
                new Placilo { RezervacijaId = 1, UporabnikId = "ana", Znesek = 40m, Status = StatusPlacila.Uspesno, Kartica = "Visa •••• 4242", Referenca = "R1", Ustvarjeno = Zdaj },
                new Placilo { RezervacijaId = 3, UporabnikId = "izbrisan", Znesek = 20m, Status = StatusPlacila.Zavrnjeno, Kartica = "Visa •••• 0002", Referenca = "R2", Ustvarjeno = Zdaj });
            baza.Kontekst.SaveChanges();
            return (tabor, lent);
        }

        [TestMethod]
        public async Task Test_Prostori()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            CollectionAssert.AreEqual(new[] { "Lent", "Tabor" }, (await Service(baza).ProstoriAsync(Marko)).Select(p => p.Naziv).ToArray());
            Assert.HasCount(3, await Service(baza).ProstoriAsync(Admin));
        }

        [TestMethod]
        public async Task Test_Izvozi_VsiMojiProstori()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var rezultat = await Service(baza).IzvoziAsync(new IzvozPodatki { Kontakti = true }, Marko);

            Assert.AreEqual(IzidIzvoza.Uspeh, rezultat.Izid);
            Assert.AreEqual(3, rezultat.SteviloVrstic);
            Assert.AreEqual("Izvoženih rezervacij: 3.", rezultat.Sporocilo);
            Assert.AreEqual("rezervacije_2026-12-15_2000.xlsx", rezultat.ImeDatoteke);
            var vrstice = Preberi(rezultat.Datoteka!);
            CollectionAssert.AreEqual(
                new[] { "Št.", "Prostor", "Datum", "Začetek", "Konec", "Trajanje (h)", "Uporabnik / stranka", "E-pošta / kontakt", "Status", "Cena", "Plačano", "Vrsta", "Oddano" },
                vrstice[0].Select(c => c.Vrednost).ToArray());
            CollectionAssert.AreEqual(new[] { "1", "Tabor" }, vrstice[1].Take(2).Select(c => c.Vrednost).ToArray());
            Assert.AreEqual("2", vrstice[1][5].Vrednost);
            CollectionAssert.AreEqual(new[] { "Ana Novak", "ana@demo.si", "Potrjena", "40", "da", "spletna" }, vrstice[1].Skip(6).Take(6).Select(c => c.Vrednost).ToArray());
            CollectionAssert.AreEqual(new[] { "ŠD Brezno", "041", "Potrjena", "20", "ne", "ročni vnos" }, vrstice[2].Skip(6).Take(6).Select(c => c.Vrednost).ToArray());
            CollectionAssert.AreEqual(new[] { "Neznan uporabnik", null, "Čaka na potrditev", "20", "ne", "serija" }, vrstice[3].Skip(6).Take(6).Select(c => c.Vrednost).ToArray());
            Assert.AreEqual(Zdaj.ToOADate().ToString("R", CultureInfo.InvariantCulture), vrstice[1][12].Vrednost);
        }

        [TestMethod]
        public async Task Test_Izvozi_Filtri()
        {
            using var baza = new TestnaBaza();
            var (tabor, _) = Pripravi(baza);
            var service = Service(baza);

            var brezKontaktov = Preberi((await service.IzvoziAsync(new IzvozPodatki(), Marko)).Datoteka!);
            Assert.HasCount(12, brezKontaktov[0]);
            Assert.AreEqual(2, (await service.IzvoziAsync(new IzvozPodatki { ProstorId = tabor.Id }, Marko)).SteviloVrstic);
            Assert.AreEqual(1, (await service.IzvoziAsync(new IzvozPodatki { Status = StatusRezervacije.NeObdelana }, Marko)).SteviloVrstic);
            Assert.AreEqual(2, (await service.IzvoziAsync(new IzvozPodatki { Od = new DateOnly(2026, 12, 18) }, Marko)).SteviloVrstic);
            Assert.AreEqual(2, (await service.IzvoziAsync(new IzvozPodatki { Do = new DateOnly(2026, 12, 18) }, Marko)).SteviloVrstic);
            Assert.AreEqual(4, (await service.IzvoziAsync(new IzvozPodatki(), Admin)).SteviloVrstic);
            var prazen = await service.IzvoziAsync(new IzvozPodatki { Od = new DateOnly(2030, 1, 1) }, Marko);
            Assert.AreEqual(0, prazen.SteviloVrstic);
            Assert.HasCount(1, Preberi(prazen.Datoteka!));
        }

        [TestMethod]
        public async Task Test_Izvozi_Neveljavno()
        {
            using var baza = new TestnaBaza();
            var (tabor, _) = Pripravi(baza);
            var service = Service(baza);

            Assert.AreEqual(IzidIzvoza.NiNajden, (await service.IzvoziAsync(new IzvozPodatki { ProstorId = 999 }, Marko)).Izid);
            var tuj = await service.IzvoziAsync(new IzvozPodatki { ProstorId = tabor.Id }, Luka);
            Assert.AreEqual(IzidIzvoza.Prepovedano, tuj.Izid);
            Assert.AreEqual(RezultatProstora.Tuj.Sporocilo, tuj.Sporocilo);
            Assert.AreEqual(IzidIzvoza.Uspeh, (await service.IzvoziAsync(new IzvozPodatki { ProstorId = tabor.Id }, Admin)).Izid);
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.IzvoziAsync(null!, Marko));
        }

        [TestMethod]
        public void Test_Validacija()
        {
            Assert.HasCount(1, new IzvozPodatki { Od = new DateOnly(2027, 1, 2), Do = new DateOnly(2027, 1, 1) }.Validate(null!));
            Assert.IsEmpty(new IzvozPodatki { Od = new DateOnly(2027, 1, 1), Do = new DateOnly(2027, 1, 1) }.Validate(null!));
            Assert.IsEmpty(new IzvozPodatki { Od = new DateOnly(2027, 1, 1) }.Validate(null!));
            Assert.IsEmpty(new IzvozViewModel().Prostori);
        }

        // ---------- Kontrolerja ----------

        private sealed class LazniIzvoz : IIzvozService
        {
            public RezultatIzvoza Rezultat { get; set; } = new(IzidIzvoza.Uspeh, "Izvoženih rezervacij: 2.", [1, 2, 3], "rezervacije.xlsx", 2);

            public Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo) =>
                Task.FromResult<IReadOnlyList<SportniProstor>>([new SportniProstor { Id = 1, Naziv = "Tabor" }]);

            public Task<RezultatIzvoza> IzvoziAsync(IzvozPodatki podatki, Izvajalec kdo) => Task.FromResult(Rezultat);
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
        };

        private static IzvozController Kontroler(LazniIzvoz izvoz) => new(izvoz)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        [TestMethod]
        public async Task Test_Kontroler()
        {
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(IzvozController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(IzvozApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            var izvoz = new LazniIzvoz();

            var view = (ViewResult)await Kontroler(izvoz).Index();
            Assert.HasCount(1, ((IzvozViewModel)view.Model!).Prostori);

            var datoteka = (FileContentResult)await Kontroler(izvoz).Prenesi(new IzvozPodatki());
            Assert.AreEqual(XlsxZapis.TipVsebine, datoteka.ContentType);
            Assert.AreEqual("rezervacije.xlsx", datoteka.FileDownloadName);

            var neveljaven = Kontroler(izvoz);
            neveljaven.ModelState.AddModelError("Izvoz.Do", "Napaka.");
            var podatki = new IzvozPodatki { Kontakti = true };
            Assert.AreSame(podatki, ((IzvozViewModel)((ViewResult)await neveljaven.Prenesi(podatki)).Model!).Izvoz);

            izvoz.Rezultat = new(IzidIzvoza.Prepovedano, "Tuj.");
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(izvoz).Prenesi(new IzvozPodatki()));
            izvoz.Rezultat = new(IzidIzvoza.NiNajden, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(izvoz).Prenesi(new IzvozPodatki()));
        }

        [TestMethod]
        public async Task Test_Api()
        {
            var izvoz = new LazniIzvoz();
            var api = new IzvozApiController(izvoz) { ControllerContext = new ControllerContext { HttpContext = Http() } };

            var datoteka = (FileContentResult)await api.Izvozi(new IzvozPodatki());

            Assert.AreEqual("rezervacije.xlsx", datoteka.FileDownloadName);
            Assert.AreEqual("2", api.Response.Headers[IzvozApiController.GlavaSteviloVrstic].ToString());

            foreach (var (izid, status) in new[] { (IzidIzvoza.NiNajden, 404), (IzidIzvoza.Prepovedano, 403) })
            {
                izvoz.Rezultat = new(izid, "Napaka.");
                var napaka = (ObjectResult)await new IzvozApiController(izvoz) { ControllerContext = new ControllerContext { HttpContext = Http() } }.Izvozi(new IzvozPodatki());
                Assert.AreEqual(status, napaka.StatusCode);
                Assert.AreEqual("Napaka.", ((ProblemDetails)napaka.Value!).Title);
            }
        }
    }
}
