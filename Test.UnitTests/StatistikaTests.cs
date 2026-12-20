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
    // Osnovna statistika zasedenosti za upravljalce (US-40).
    [TestClass]
    public sealed class StatistikaTests
    {
        // Torek, 15. 12. 2026 ob 20:00; privzeto obdobje je 16. 11.–15. 12.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static StatistikaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static Rezervacija R(int id, SportniProstor p, DateTime zacetek, int ure, StatusRezervacije status) => new()
        {
            Id = id, SportniProstorId = p.Id, UporabnikId = "ana", Zacetek = zacetek, Konec = zacetek.AddHours(ure), Status = status, Cena = 20m * ure
        };

        private static (int Tabor, int Lent, int Tuj) Pripravi(TestnaBaza baza)
        {
            var tabor = baza.Dodaj("Tabor");
            var lent = baza.Dodaj("Lent");
            var tuj = baza.Dodaj("Tuj");
            tabor.UpravljalecId = lent.UpravljalecId = "marko";
            tuj.UpravljalecId = "luka";
            baza.Kontekst.Rezervacije.AddRange(
                R(1, tabor, new DateTime(2026, 12, 1, 10, 0, 0), 2, StatusRezervacije.Potrjena),
                R(2, tabor, new DateTime(2026, 12, 2, 10, 0, 0), 1, StatusRezervacije.NeObdelana),
                R(3, tabor, new DateTime(2026, 12, 3, 10, 0, 0), 1, StatusRezervacije.Zavrnjena),
                R(4, tabor, new DateTime(2026, 12, 3, 12, 0, 0), 1, StatusRezervacije.Preklicana),
                R(5, lent, new DateTime(2026, 12, 2, 8, 0, 0), 3, StatusRezervacije.Potrjena),
                R(6, tabor, new DateTime(2026, 11, 30, 21, 0, 0), 1, StatusRezervacije.Potrjena),
                R(7, tabor, new DateTime(2026, 12, 4, 10, 0, 0), 1, StatusRezervacije.Potrjena),
                R(8, tuj, new DateTime(2026, 12, 2, 10, 0, 0), 1, StatusRezervacije.Potrjena));
            baza.Kontekst.BlokadeTerminov.Add(new BlokadaTermina
            {
                SportniProstorId = tabor.Id, Zacetek = new DateTime(2026, 12, 2, 14, 0, 0), Konec = new DateTime(2026, 12, 2, 16, 0, 0), Razlog = "Čiščenje", UstvarilId = "marko"
            });
            baza.Kontekst.SaveChanges();
            return (tabor.Id, lent.Id, tuj.Id);
        }

        // ---------- Izbira obdobja ----------

        [TestMethod]
        public void Test_Podatki_Obdobje()
        {
            var danes = new DateOnly(2026, 12, 15);
            Assert.AreEqual((new DateOnly(2026, 11, 16), danes), new StatistikaPodatki().Obdobje(danes));
            Assert.AreEqual((new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 30)), new StatistikaPodatki { Od = new DateOnly(2027, 1, 1) }.Obdobje(danes));
            Assert.AreEqual((new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 31)), new StatistikaPodatki { Do = new DateOnly(2026, 12, 31) }.Obdobje(danes));
            Assert.AreEqual((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3)),
                new StatistikaPodatki { Od = new DateOnly(2026, 12, 1), Do = new DateOnly(2026, 12, 3) }.Obdobje(danes));
        }

        [TestMethod]
        public void Test_Podatki_Validacija()
        {
            var obrnjeno = new StatistikaPodatki { Od = new DateOnly(2027, 1, 2), Do = new DateOnly(2027, 1, 1) }.Validate(null!).ToList();
            Assert.HasCount(1, obrnjeno);
            Assert.AreEqual("Končni datum mora biti enak ali poznejši od začetnega.", obrnjeno[0].ErrorMessage);

            var predolgo = new StatistikaPodatki { Od = new DateOnly(2026, 1, 1), Do = new DateOnly(2027, 1, 2) }.Validate(null!).ToList();
            Assert.HasCount(1, predolgo);
            Assert.AreEqual("Izbrano obdobje je lahko dolgo največ 366 dni.", predolgo[0].ErrorMessage);

            Assert.IsEmpty(new StatistikaPodatki { Od = new DateOnly(2026, 1, 1), Do = new DateOnly(2027, 1, 1) }.Validate(null!));
            Assert.IsEmpty(new StatistikaPodatki { Od = new DateOnly(2027, 1, 1) }.Validate(null!));
            Assert.IsEmpty(new StatistikaPodatki().Validate(null!));
        }

        [TestMethod]
        public void Test_StatusiRezervacij()
        {
            Assert.AreEqual(new StatusiRezervacij(5, 2, 1, 1, 1), StatusiRezervacij.Iz(
            [
                StatusRezervacije.NeObdelana, StatusRezervacije.Potrjena, StatusRezervacije.NeObdelana, StatusRezervacije.Zavrnjena, StatusRezervacije.Preklicana
            ]));
            Assert.AreEqual(new StatusiRezervacij(0, 0, 0, 0, 0), StatusiRezervacij.Iz([]));
        }

        // ---------- Izračun statistike ----------

        [TestMethod]
        public async Task Test_Statistika_Upravljalec()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var rezultat = await Service(baza).PridobiAsync(new StatistikaPodatki { Od = new DateOnly(2026, 12, 1), Do = new DateOnly(2026, 12, 3) }, Marko);

            Assert.AreEqual(IzidProstora.Uspeh, rezultat.Izid);
            var s = rezultat.Statistika!;
            Assert.AreEqual(new DateOnly(2026, 12, 1), s.Od);
            Assert.AreEqual(new DateOnly(2026, 12, 3), s.Do);
            Assert.AreEqual(3, s.Dni);
            Assert.AreEqual(new StatusiRezervacij(5, 1, 2, 1, 1), s.Rezervacije);
            Assert.AreEqual(100m, s.VrednostPotrjenih);
            Assert.AreEqual(new Zasedenost(84, 6, 2), s.Zasedenost);
            Assert.AreEqual(7.3, s.Zasedenost.Odstotek);
            Assert.AreEqual(76, s.Zasedenost.Prostih);

            CollectionAssert.AreEqual(new[] { "Lent", "Tabor" }, s.Prostori.Select(p => p.Naziv).ToArray());
            var lent = s.Prostori[0];
            Assert.AreEqual(new StatusiRezervacij(1, 0, 1, 0, 0), lent.Rezervacije);
            Assert.AreEqual(60m, lent.VrednostPotrjenih);
            Assert.AreEqual(new Zasedenost(42, 3, 0), lent.Zasedenost);
            Assert.AreEqual(7.1, lent.Zasedenost.Odstotek);
            var tabor = s.Prostori[1];
            Assert.AreEqual(new StatusiRezervacij(4, 1, 1, 1, 1), tabor.Rezervacije);
            Assert.AreEqual(40m, tabor.VrednostPotrjenih);
            Assert.AreEqual(new Zasedenost(42, 3, 2), tabor.Zasedenost);
            Assert.AreEqual(7.5, tabor.Zasedenost.Odstotek);

            CollectionAssert.AreEqual(
                new[]
                {
                    new DanStatistike(new DateOnly(2026, 12, 1), new Zasedenost(28, 2, 0)),
                    new DanStatistike(new DateOnly(2026, 12, 2), new Zasedenost(28, 4, 2)),
                    new DanStatistike(new DateOnly(2026, 12, 3), new Zasedenost(28, 0, 0))
                },
                s.Dnevi.ToArray());
        }

        [TestMethod]
        public async Task Test_Statistika_PrivzetoObdobje()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var s = (await Service(baza).PridobiAsync(new StatistikaPodatki(), Marko)).Statistika!;

            Assert.AreEqual(new DateOnly(2026, 11, 16), s.Od);
            Assert.AreEqual(new DateOnly(2026, 12, 15), s.Do);
            Assert.AreEqual(30, s.Dni);
            Assert.HasCount(30, s.Dnevi);
            Assert.AreEqual(new StatusiRezervacij(7, 1, 4, 1, 1), s.Rezervacije);
            Assert.AreEqual(140m, s.VrednostPotrjenih);
        }

        [TestMethod]
        public async Task Test_Statistika_IzbranProstor()
        {
            using var baza = new TestnaBaza();
            var (tabor, _, tuj) = Pripravi(baza);
            var service = Service(baza);

            var samoTabor = (await service.PridobiAsync(new StatistikaPodatki { ProstorId = tabor, Od = new DateOnly(2026, 12, 2), Do = new DateOnly(2026, 12, 2) }, Marko)).Statistika!;
            Assert.AreEqual("Tabor", samoTabor.Prostori.Single().Naziv);
            Assert.AreEqual(new StatusiRezervacij(1, 1, 0, 0, 0), samoTabor.Rezervacije);
            Assert.AreEqual(new Zasedenost(14, 1, 2), samoTabor.Zasedenost);

            // Administrator vidi tudi tuje prostore; obdobje traja 30 dni od izbranega začetka.
            var tujAdmin = (await service.PridobiAsync(new StatistikaPodatki { ProstorId = tuj, Od = new DateOnly(2026, 12, 2) }, Admin)).Statistika!;
            Assert.AreEqual(new DateOnly(2026, 12, 31), tujAdmin.Do);
            Assert.AreEqual(new Zasedenost(420, 1, 0), tujAdmin.Zasedenost);
            Assert.AreEqual(20m, tujAdmin.VrednostPotrjenih);
        }

        [TestMethod]
        public async Task Test_Statistika_VsiProstoriAdministratorja()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var s = (await Service(baza).PridobiAsync(new StatistikaPodatki { Od = new DateOnly(2026, 12, 2), Do = new DateOnly(2026, 12, 2) }, Admin)).Statistika!;

            CollectionAssert.AreEqual(new[] { "Lent", "Tabor", "Tuj" }, s.Prostori.Select(p => p.Naziv).ToArray());
            Assert.AreEqual(new StatusiRezervacij(3, 1, 2, 0, 0), s.Rezervacije);
            Assert.AreEqual(new Zasedenost(42, 5, 2), s.Zasedenost);
        }

        [TestMethod]
        public async Task Test_Statistika_TujInNeobstojecProstor()
        {
            using var baza = new TestnaBaza();
            var (_, _, tuj) = Pripravi(baza);
            var service = Service(baza);

            var tuji = await service.PridobiAsync(new StatistikaPodatki { ProstorId = tuj }, Marko);
            Assert.AreEqual(IzidProstora.Prepovedano, tuji.Izid);
            Assert.AreEqual("Ta prostor upravlja drug upravljalec.", tuji.Sporocilo);
            Assert.IsNull(tuji.Statistika);

            var neobstojec = await service.PridobiAsync(new StatistikaPodatki { ProstorId = 999 }, Marko);
            Assert.AreEqual(IzidProstora.NiNajden, neobstojec.Izid);
            Assert.AreEqual("Prostor ne obstaja.", neobstojec.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Statistika_BrezProstorov()
        {
            using var baza = new TestnaBaza();
            var service = Service(baza);

            var s = (await service.PridobiAsync(new StatistikaPodatki(), Marko)).Statistika!;

            Assert.IsEmpty(s.Prostori);
            Assert.AreEqual(Zasedenost.Prazna, s.Zasedenost);
            Assert.AreEqual(0m, s.VrednostPotrjenih);
            Assert.IsTrue(s.Dnevi.All(d => d.Zasedenost == Zasedenost.Prazna));
            Assert.IsEmpty(await service.ProstoriAsync(Marko));
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PridobiAsync(null!, Marko));
        }

        [TestMethod]
        public async Task Test_Prostori()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);
            var service = Service(baza);

            CollectionAssert.AreEqual(new[] { "Lent", "Tabor" }, (await service.ProstoriAsync(Marko)).Select(p => p.Naziv).ToArray());
            Assert.HasCount(3, await service.ProstoriAsync(Admin));
        }

        // ---------- Kontrolerja ----------

        private sealed class LaznaStatistika(RezultatStatistike rezultat) : IStatistikaService
        {
            public static readonly IReadOnlyList<SportniProstor> Prostori = [new SportniProstor { Id = 1, Naziv = "Tabor" }];
            public StatistikaPodatki? Podatki { get; private set; }
            public Izvajalec? Kdo { get; private set; }

            public Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo) => Task.FromResult(Prostori);

            public Task<RezultatStatistike> PridobiAsync(StatistikaPodatki podatki, Izvajalec kdo)
            {
                Podatki = podatki;
                Kdo = kdo;
                return Task.FromResult(rezultat);
            }
        }

        private static readonly Statistika Primer = new(
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), 1, new StatusiRezervacij(0, 0, 0, 0, 0), 0m, Zasedenost.Prazna, [], []);

        private static ControllerContext Kontekst() => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
            }
        };

        private static StatistikaController Kontroler(IStatistikaService service) => new(service) { ControllerContext = Kontekst() };

        private static StatistikaApiController Api(IStatistikaService service) => new(service) { ControllerContext = Kontekst() };

        [TestMethod]
        public void Test_Kontrolerja_Avtorizacija()
        {
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(StatistikaController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(StatistikaApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var uspeh = new LaznaStatistika(new RezultatStatistike(IzidProstora.Uspeh, Primer));
            var podatki = new StatistikaPodatki { ProstorId = 1 };
            var view = (ViewResult)await Kontroler(uspeh).Index(podatki);
            var model = (StatistikaViewModel)view.Model!;
            Assert.AreSame(Primer, model.Statistika);
            Assert.AreSame(podatki, model.Podatki);
            Assert.AreSame(LaznaStatistika.Prostori, model.Prostori);
            Assert.AreSame(podatki, uspeh.Podatki);
            Assert.AreEqual(new Izvajalec("marko", false), uspeh.Kdo);

            var neveljaven = Kontroler(uspeh);
            neveljaven.ModelState.AddModelError("Do", "Napaka.");
            var napaka = (StatistikaViewModel)((ViewResult)await neveljaven.Index(new StatistikaPodatki())).Model!;
            Assert.IsNull(napaka.Statistika);
            Assert.AreSame(LaznaStatistika.Prostori, napaka.Prostori);

            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(new LaznaStatistika(new RezultatStatistike(IzidProstora.Prepovedano))).Index(podatki));
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(new LaznaStatistika(new RezultatStatistike(IzidProstora.NiNajden))).Index(podatki));
        }

        [TestMethod]
        public async Task Test_Api_Pridobi()
        {
            var ok = (OkObjectResult)(await Api(new LaznaStatistika(new RezultatStatistike(IzidProstora.Uspeh, Primer))).Pridobi(new StatistikaPodatki())).Result!;
            Assert.AreSame(Primer, ok.Value);

            var ni = (ObjectResult)(await Api(new LaznaStatistika(new RezultatStatistike(IzidProstora.NiNajden, Sporocilo: "Prostor ne obstaja."))).Pridobi(new StatistikaPodatki())).Result!;
            Assert.AreEqual(404, ni.StatusCode);
            Assert.AreEqual("Prostor ne obstaja.", ((ProblemDetails)ni.Value!).Title);

            var tuj = (ObjectResult)(await Api(new LaznaStatistika(new RezultatStatistike(IzidProstora.Prepovedano, Sporocilo: "Ta prostor upravlja drug upravljalec."))).Pridobi(new StatistikaPodatki())).Result!;
            Assert.AreEqual(403, tuj.StatusCode);
            Assert.AreEqual(403, ((ProblemDetails)tuj.Value!).Status);
        }
    }
}
