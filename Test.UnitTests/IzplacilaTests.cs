using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;

namespace Test.UnitTests
{
    // Sledenje izplačilom upravljalcem (US-32).
    [TestClass]
    public sealed class IzplacilaTests
    {
        // Četrtek, 3. 12. 2026: december je v obračunu, november pripravljen (izplačilo 5. 12.), oktober izplačan.
        private static readonly DateTime Zdaj = new(2026, 12, 3, 10, 0, 0);

        private static IzplacilaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static Placilo P(int id, int? rezervacija, decimal znesek, StatusPlacila status, DateTime cas) => new()
        {
            Id = id, RezervacijaId = rezervacija, UporabnikId = "ana", Znesek = znesek, Status = status, Kartica = "Visa •••• 4242", Referenca = "R" + id, Ustvarjeno = cas
        };

        private static Vracilo V(int placilo, decimal znesek, StatusVracila status, DateTime cas) => new()
        {
            PlaciloId = placilo, Znesek = znesek, Status = status, Pravilo = "Polno vračilo", IzvedelId = "marko", Ustvarjeno = cas
        };

        private static void Pripravi(TestnaBaza baza)
        {
            var tabor = baza.Dodaj("Tabor");
            var tuj = baza.Dodaj("Tuj");
            tabor.UpravljalecId = "marko";
            tuj.UpravljalecId = "luka";
            Rezervacija R(int id, SportniProstor p) => new()
            {
                Id = id, SportniProstorId = p.Id, UporabnikId = "ana", Zacetek = Zdaj.AddDays(id), Konec = Zdaj.AddDays(id).AddHours(1), Status = StatusRezervacije.Potrjena
            };
            baza.Kontekst.Rezervacije.AddRange(R(1, tabor), R(2, tabor), R(3, tuj));
            baza.Kontekst.Placila.AddRange(
                P(1, 1, 100m, StatusPlacila.Uspesno, new DateTime(2026, 10, 10, 9, 0, 0)),
                P(2, 2, 50m, StatusPlacila.Vrnjeno, new DateTime(2026, 11, 20, 9, 0, 0)),
                P(3, 1, 40m, StatusPlacila.Uspesno, new DateTime(2026, 11, 28, 9, 0, 0)),
                P(4, 1, 30m, StatusPlacila.Zavrnjeno, new DateTime(2026, 11, 28, 9, 0, 0)),
                P(5, 3, 70m, StatusPlacila.Uspesno, new DateTime(2026, 11, 15, 9, 0, 0)),
                P(6, 1, 20m, StatusPlacila.Uspesno, new DateTime(2026, 12, 2, 9, 0, 0)),
                P(7, null, 99m, StatusPlacila.Uspesno, new DateTime(2026, 12, 2, 9, 0, 0)));
            baza.Kontekst.Vracila.AddRange(
                V(2, 50m, StatusVracila.Izvedeno, new DateTime(2026, 11, 25, 9, 0, 0)),
                V(3, 10m, StatusVracila.Neuspesno, new DateTime(2026, 11, 29, 9, 0, 0)),
                V(1, 10m, StatusVracila.Izvedeno, new DateTime(2026, 12, 1, 9, 0, 0)));
            baza.Kontekst.SaveChanges();
        }

        [TestMethod]
        public async Task Test_Izplacila_Upravljalec()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var pregled = await Service(baza).PridobiAsync(new Izvajalec("marko", false));

            CollectionAssert.AreEqual(
                new[]
                {
                    new IzplaciloDto("2026-12", new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), 1, 20m, 10m, 0.50m, 9.50m,
                        StatusIzplacila.VObracunu, new DateOnly(2027, 1, 5)),
                    new IzplaciloDto("2026-11", new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), 2, 90m, 50m, 2.00m, 38.00m,
                        StatusIzplacila.Pripravljeno, new DateOnly(2026, 12, 5)),
                    new IzplaciloDto("2026-10", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), 1, 100m, 0m, 5.00m, 95.00m,
                        StatusIzplacila.Izplacano, new DateOnly(2026, 11, 5))
                },
                pregled.Izplacila.ToArray());
            Assert.AreEqual(95.00m, pregled.Izplacano);
            Assert.AreEqual(47.50m, pregled.VCakanju);
            Assert.AreEqual(142.50m, pregled.Skupaj);
        }

        [TestMethod]
        public async Task Test_Izplacila_AdministratorInBrezPlacil()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);

            var november = (await Service(baza).PridobiAsync(new Izvajalec("admin", true))).Izplacila[1];
            Assert.AreEqual(3, november.Placil);
            Assert.AreEqual(160m, november.Bruto);
            Assert.AreEqual(5.50m, november.Provizija);
            Assert.AreEqual(104.50m, november.Znesek);

            var prazno = await Service(baza).PridobiAsync(new Izvajalec("maja", false));
            Assert.IsEmpty(prazno.Izplacila);
            Assert.AreEqual(0m, prazno.Skupaj);
        }

        [TestMethod]
        public async Task Test_Kontrolerja()
        {
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(IzplacilaController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            Assert.AreEqual("Upravljalec,Administrator", ((AuthorizeAttribute)typeof(IzplacilaApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            using var baza = new TestnaBaza();
            Pripravi(baza);
            var kontekst = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
                }
            };

            var view = (ViewResult)await new IzplacilaController(Service(baza)) { ControllerContext = kontekst }.Index();
            Assert.HasCount(3, ((PregledIzplacil)view.Model!).Izplacila);

            var ok = (OkObjectResult)(await new IzplacilaApiController(Service(baza)) { ControllerContext = kontekst }.Pridobi()).Result!;
            Assert.AreEqual(142.50m, ((PregledIzplacil)ok.Value!).Skupaj);
        }
    }
}
