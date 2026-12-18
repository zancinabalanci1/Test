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
    // Testi potrjevanja rezervacij (US-24, US-10).
    [TestClass]
    public sealed class RezervacijeUpravljalecTests
    {
        private static readonly SportniProstor Lent = new() { Id = 2, Naziv = "Športna dvorana Lent" };

        private static readonly Rezervacija Primer = new()
        {
            Id = 7,
            SportniProstorId = 2,
            SportniProstor = Lent,
            UporabnikId = "ana",
            Zacetek = new DateTime(2026, 12, 20, 10, 0, 0),
            Konec = new DateTime(2026, 12, 20, 12, 0, 0)
        };

        private sealed class LaznoUpravljanje : IUpravljanjeRezervacijService
        {
            public RezultatOdlocitve Rezultat { get; set; } = new(IzidOdlocitve.Uspeh, "Odločeno.");
            public (Izvajalec Kdo, bool SamoCakajoce)? PrejetPregled { get; private set; }
            public (int Id, string? Razlog, Izvajalec Kdo)? PrejetaOdlocitev { get; private set; }

            public Task<IReadOnlyList<RezervacijaZaUpravljalca>> PrihajajoceAsync(Izvajalec kdo, bool samoCakajoce)
            {
                PrejetPregled = (kdo, samoCakajoce);
                return Task.FromResult<IReadOnlyList<RezervacijaZaUpravljalca>>(
                [
                    new(7, 2, "Športna dvorana Lent", "Ana Novak", "ana@primer.si", Primer.Zacetek, Primer.Konec,
                        StatusRezervacije.NeObdelana, "Čaka na potrditev", 160m, null)
                ]);
            }

            public Task<RezultatOdlocitve> PotrdiAsync(int id, Izvajalec kdo)
            {
                PrejetaOdlocitev = (id, null, kdo);
                return Task.FromResult(Rezultat);
            }

            public Task<RezultatOdlocitve> ZavrniAsync(int id, string? razlog, Izvajalec kdo)
            {
                PrejetaOdlocitev = (id, razlog, kdo);
                return Task.FromResult(Rezultat);
            }
        }

        private sealed class LazneRezervacije : IRezervacijaService
        {
            public RezultatRezervacije Rezultat { get; set; } = RezultatRezervacije.Uspesno(Primer);
            public (int ProstorId, DateTime Zacetek, string Uporabnik, int Ure)? PrejetaNova { get; private set; }
            public string? PrejetiUporabnik { get; private set; }

            public Task<KoledarViewModel?> PridobiKoledarAsync(int prostorId, DateOnly zacetniDan, int steviloDni = 7) =>
                throw new NotSupportedException();

            public Task<NovaRezervacijaViewModel?> PripraviRezervacijoAsync(int prostorId, DateTime zacetek) =>
                throw new NotSupportedException();

            public Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId, int trajanjeUr = 1)
            {
                PrejetaNova = (prostorId, zacetek, uporabnikId, trajanjeUr);
                return Task.FromResult(Rezultat);
            }

            public Task<Rezervacija?> PridobiAsync(int id) => throw new NotSupportedException();

            public RezultatIzracunaCene Izracun { get; set; } = new(null, null, RezervacijaService.NeobstojecProstor);

            public Task<RezultatIzracunaCene> IzracunajCenoAsync(int prostorId, DateTime zacetek, int trajanjeUr) =>
                Task.FromResult(Izracun);

            public Task<MojeRezervacijeViewModel> PridobiMojeRezervacijeAsync(string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult(new MojeRezervacijeViewModel
                {
                    Prihajajoce = [Primer],
                    Zakljucene = [new Rezervacija { Id = 3, SportniProstor = Lent, Status = StatusRezervacije.Zavrnjena }]
                });
            }

            public Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId)
            {
                PrejetiUporabnik = uporabnikId;
                return Task.FromResult(Rezultat);
            }
        }

        private static HttpContext Http(string? id = "marko") => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(id is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
        };

        private static int? Status(IActionResult? rezultat) => (rezultat as ObjectResult)?.StatusCode;

        // ---------- MVC: /UpravljanjeRezervacij ----------

        private static UpravljanjeRezervacijController Mvc(LaznoUpravljanje upravljanje)
        {
            var http = Http();
            return new UpravljanjeRezervacijController(upravljanje)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Mvc_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator",
                typeof(UpravljanjeRezervacijController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }

        [TestMethod]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public async Task Test_Mvc_Index(bool vse, bool samoCakajoce)
        {
            var upravljanje = new LaznoUpravljanje();

            var model = (await Mvc(upravljanje).Index(vse) as ViewResult)?.Model as RezervacijeZaUpravljalcaViewModel;

            Assert.AreEqual(samoCakajoce, model?.SamoCakajoce);
            Assert.HasCount(1, model!.Rezervacije);
            Assert.AreEqual((new Izvajalec("marko", false), samoCakajoce), upravljanje.PrejetPregled);
        }

        [TestMethod]
        public async Task Test_Mvc_Potrdi_SporociloInNazaj()
        {
            var upravljanje = new LaznoUpravljanje();
            var controller = Mvc(upravljanje);

            var rezultat = await controller.Potrdi(7, vse: true) as RedirectToActionResult;

            Assert.AreEqual(nameof(UpravljanjeRezervacijController.Index), rezultat?.ActionName);
            Assert.AreEqual(true, rezultat?.RouteValues?["vse"]);
            Assert.AreEqual("Odločeno.", controller.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual(7, upravljanje.PrejetaOdlocitev?.Id);
        }

        [TestMethod]
        public async Task Test_Mvc_Zavrni_Konflikt_Napaka()
        {
            var upravljanje = new LaznoUpravljanje { Rezultat = new(IzidOdlocitve.Konflikt, "Že odločeno.") };
            var controller = Mvc(upravljanje);

            Assert.IsInstanceOfType<RedirectToActionResult>(await controller.Zavrni(7, "Razlog"));
            Assert.AreEqual("Že odločeno.", controller.TempData[UporabnikiController.KljucNapake]);
            Assert.AreEqual("Razlog", upravljanje.PrejetaOdlocitev?.Razlog);
        }

        [TestMethod]
        public async Task Test_Mvc_NeobstojecaInTuja()
        {
            var upravljanje = new LaznoUpravljanje { Rezultat = new(IzidOdlocitve.NiNajdena, "Ne obstaja.") };
            Assert.IsInstanceOfType<NotFoundResult>(await Mvc(upravljanje).Potrdi(9));

            upravljanje.Rezultat = new(IzidOdlocitve.Prepovedano, "Tuja.");
            Assert.IsInstanceOfType<ForbidResult>(await Mvc(upravljanje).Zavrni(9, null));
        }

        // ---------- API: /api/rezervacije ----------

        private static RezervacijeApiController Api(LazneRezervacije rezervacije, LaznoUpravljanje upravljanje, string? id = "ana") =>
            new(rezervacije, upravljanje) { ControllerContext = new ControllerContext { HttpContext = Http(id) } };

        [TestMethod]
        public void Test_Api_ZahtevaPrijavoInVlogoZaOdlocanje()
        {
            Assert.IsNotNull(typeof(RezervacijeApiController).GetCustomAttribute<AuthorizeAttribute>());
            foreach (var metoda in new[] { "ZaUpravljalca", "Potrdi", "Zavrni" })
            {
                Assert.AreEqual("Upravljalec,Administrator",
                    typeof(RezervacijeApiController).GetMethod(metoda)!.GetCustomAttribute<AuthorizeAttribute>()?.Roles, metoda);
            }
        }

        [TestMethod]
        public async Task Test_Api_Moje()
        {
            var rezervacije = new LazneRezervacije();

            var odgovor = (await Api(rezervacije, new LaznoUpravljanje()).Moje()).Result as OkObjectResult;

            var moje = odgovor?.Value as MojeRezervacijeDto;
            Assert.AreEqual(7, moje?.Prihajajoce.Single().Id);
            Assert.AreEqual("Športna dvorana Lent", moje?.Prihajajoce.Single().Prostor);
            Assert.AreEqual(StatusRezervacije.Zavrnjena, moje?.Zgodovina.Single().Status);
            Assert.AreEqual("ana", rezervacije.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Api_Moje_BrezIdUporabnika()
        {
            var rezervacije = new LazneRezervacije();

            await Api(rezervacije, new LaznoUpravljanje(), id: null).Moje();

            Assert.AreEqual(string.Empty, rezervacije.PrejetiUporabnik);
        }

        [TestMethod]
        public async Task Test_Api_Ustvari_201()
        {
            var rezervacije = new LazneRezervacije();
            var zahteva = new NovaRezervacijaZahteva { ProstorId = 2, Zacetek = Primer.Zacetek, TrajanjeUr = 2 };

            var odgovor = (await Api(rezervacije, new LaznoUpravljanje()).Ustvari(zahteva)).Result as CreatedResult;

            Assert.AreEqual("/api/rezervacije/7", odgovor?.Location);
            Assert.AreEqual("Čaka na potrditev", (odgovor?.Value as RezervacijaDto)?.StatusOpis);
            Assert.AreEqual((2, Primer.Zacetek, "ana", 2), rezervacije.PrejetaNova);
        }

        [TestMethod]
        [DataRow(RezervacijaService.NeobstojecProstor, 404)]
        [DataRow(RezervacijaService.ZasedenTermin, 409)]
        [DataRow("Izbrana ura je danes že minila. Izberite poznejši termin.", 400)]
        public async Task Test_Api_Ustvari_Napake(string napaka, int status)
        {
            var rezervacije = new LazneRezervacije { Rezultat = RezultatRezervacije.Neuspesno(napaka) };
            var zahteva = new NovaRezervacijaZahteva { ProstorId = 2, Zacetek = Primer.Zacetek };

            var odgovor = (await Api(rezervacije, new LaznoUpravljanje()).Ustvari(zahteva)).Result as ObjectResult;

            Assert.AreEqual(status, odgovor?.StatusCode);
            Assert.AreEqual(napaka, (odgovor?.Value as ProblemDetails)?.Title);
        }

        [TestMethod]
        public async Task Test_Api_Preklici()
        {
            var rezervacije = new LazneRezervacije();
            var api = Api(rezervacije, new LaznoUpravljanje());

            Assert.IsInstanceOfType<NoContentResult>(await api.Preklici(7));

            rezervacije.Rezultat = RezultatRezervacije.Neuspesno(RezervacijaService.NeobstojecaRezervacija);
            Assert.AreEqual(404, Status(await api.Preklici(7)));

            rezervacije.Rezultat = RezultatRezervacije.Neuspesno("Ta rezervacija je že preklicana ali zavrnjena.");
            Assert.AreEqual(409, Status(await api.Preklici(7)));
        }

        [TestMethod]
        [DataRow(false, true)]
        [DataRow(true, false)]
        public async Task Test_Api_ZaUpravljalca(bool vse, bool samoCakajoce)
        {
            var upravljanje = new LaznoUpravljanje();

            var odgovor = (await Api(new LazneRezervacije(), upravljanje, "marko").ZaUpravljalca(vse)).Result as OkObjectResult;

            Assert.HasCount(1, (IReadOnlyList<RezervacijaZaUpravljalca>)odgovor!.Value!);
            Assert.AreEqual(samoCakajoce, upravljanje.PrejetPregled?.SamoCakajoce);
        }

        [TestMethod]
        public async Task Test_Api_Potrdi_200()
        {
            var upravljanje = new LaznoUpravljanje();

            var odgovor = await Api(new LazneRezervacije(), upravljanje, "marko").Potrdi(7) as OkObjectResult;

            Assert.AreEqual(new SporociloDto("Odločeno."), odgovor?.Value);
            Assert.AreEqual("marko", upravljanje.PrejetaOdlocitev?.Kdo.Id);
        }

        [TestMethod]
        [DataRow(IzidOdlocitve.NiNajdena, 404)]
        [DataRow(IzidOdlocitve.Prepovedano, 403)]
        [DataRow(IzidOdlocitve.Konflikt, 409)]
        [DataRow(IzidOdlocitve.Neveljavno, 400)]
        public async Task Test_Api_Zavrni_Napake(IzidOdlocitve izid, int status)
        {
            var upravljanje = new LaznoUpravljanje { Rezultat = new(izid, "Napaka.") };

            var odgovor = await Api(new LazneRezervacije(), upravljanje, "marko")
                .Zavrni(7, new ZavrnitevZahteva { Razlog = "Zaprto." }) as ObjectResult;

            Assert.AreEqual(status, odgovor?.StatusCode);
            Assert.AreEqual("Napaka.", (odgovor?.Value as ProblemDetails)?.Title);
            Assert.AreEqual("Zaprto.", upravljanje.PrejetaOdlocitev?.Razlog);
        }

        [TestMethod]
        public async Task Test_Api_Zavrni_BrezTelesa()
        {
            var upravljanje = new LaznoUpravljanje();

            await Api(new LazneRezervacije(), upravljanje, "marko").Zavrni(7, null);

            Assert.IsNull(upravljanje.PrejetaOdlocitev?.Razlog);
        }
    }
}
