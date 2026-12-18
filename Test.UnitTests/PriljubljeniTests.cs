using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Priljubljeni prostori (US-09): servis, kontroler in REST API.
    [TestClass]
    public sealed class PriljubljeniTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);

        private static PriljubljeniService Service(TestnaBaza baza, DateTime? cas = null) =>
            new(baza.Kontekst, new FiksniCas(cas ?? Zdaj));

        // ---------- Servis ----------

        [TestMethod]
        public async Task Test_Dodaj_InSeznam()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var tezno = baza.Dodaj("Tezno");
            baza.Dodaj("Tabor");

            var prvi = await Service(baza).DodajAsync("ana", lent.Id);
            await Service(baza, Zdaj.AddMinutes(5)).DodajAsync("ana", tezno.Id);

            Assert.AreEqual(IzidPriljubljenega.Uspeh, prvi.Izid);
            Assert.AreEqual("Prostor »Lent« je dodan med priljubljene.", prvi.Sporocilo);
            Assert.AreEqual("Lent", prvi.Prostor!.Naziv);
            CollectionAssert.AreEqual(new[] { "Tezno", "Lent" }, (await Service(baza).SeznamAsync("ana")).Select(p => p.Naziv).ToArray());
            Assert.AreEqual(Zdaj, baza.Kontekst.PriljubljeniProstori.Single(p => p.SportniProstorId == lent.Id).Dodano);
        }

        [TestMethod]
        public async Task Test_Dodaj_ZeObstajaInNeobstojec()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var neaktiven = baza.Dodaj("Zaprto", aktiven: false);
            var service = Service(baza);
            await service.DodajAsync("ana", lent.Id);

            var znova = await service.DodajAsync("ana", lent.Id);
            var zaprt = await service.DodajAsync("ana", neaktiven.Id);
            var ni = await service.DodajAsync("ana", 999);

            Assert.AreEqual(IzidPriljubljenega.ZeObstaja, znova.Izid);
            Assert.AreEqual("Prostor »Lent« je že med priljubljenimi.", znova.Sporocilo);
            Assert.AreEqual(IzidPriljubljenega.NiNajden, zaprt.Izid);
            Assert.AreEqual(PriljubljeniService.NeobstojecProstor, ni.Sporocilo);
            Assert.AreEqual(1, baza.Kontekst.PriljubljeniProstori.Count());
        }

        [TestMethod]
        public async Task Test_Dodaj_BrezUporabnika()
        {
            using var baza = new TestnaBaza();

            await Assert.ThrowsExactlyAsync<ArgumentException>(() => Service(baza).DodajAsync(" ", 1));
        }

        [TestMethod]
        public async Task Test_LoceniPoUporabnikihInOstanejoShranjeni()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var tezno = baza.Dodaj("Tezno");
            await Service(baza).DodajAsync("ana", lent.Id);
            await Service(baza).DodajAsync("luka", tezno.Id);
            baza.Kontekst.ChangeTracker.Clear();

            // Nov servis (kot ob ponovni prijavi) prebere isti seznam iz baze.
            var ana = await Service(baza).SeznamAsync("ana");
            var luka = await Service(baza).IdjiAsync("luka");

            Assert.AreEqual("Lent", ana.Single().Naziv);
            CollectionAssert.AreEquivalent(new[] { tezno.Id }, luka.ToArray());
            Assert.IsEmpty(await Service(baza).IdjiAsync("peter"));
        }

        [TestMethod]
        public async Task Test_NeaktivenProstorNiNaSeznamu()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            await Service(baza).DodajAsync("ana", lent.Id);

            lent.Aktiven = false;
            baza.Kontekst.SaveChanges();

            Assert.IsEmpty(await Service(baza).SeznamAsync("ana"));
            Assert.HasCount(1, await Service(baza).IdjiAsync("ana"));
        }

        [TestMethod]
        public async Task Test_Odstrani()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            await Service(baza).DodajAsync("ana", lent.Id);
            await Service(baza).DodajAsync("luka", lent.Id);
            baza.Kontekst.ChangeTracker.Clear();

            var odstranjen = await Service(baza).OdstraniAsync("ana", lent.Id);
            var znova = await Service(baza).OdstraniAsync("ana", lent.Id);

            Assert.AreEqual(IzidPriljubljenega.Uspeh, odstranjen.Izid);
            Assert.AreEqual("Prostor »Lent« je odstranjen iz priljubljenih.", odstranjen.Sporocilo);
            Assert.AreEqual(IzidPriljubljenega.NiNajden, znova.Izid);
            Assert.AreEqual(PriljubljeniService.NiMedPriljubljenimi, znova.Sporocilo);
            Assert.AreEqual("luka", baza.Kontekst.PriljubljeniProstori.Single().UporabnikId);
        }

        [TestMethod]
        public async Task Test_IzbrisSeIzbriseSProstorom()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            await Service(baza).DodajAsync("ana", lent.Id);

            baza.Kontekst.SportniProstori.Remove(lent);
            await baza.Kontekst.SaveChangesAsync();

            Assert.AreEqual(0, baza.Kontekst.PriljubljeniProstori.Count());
        }

        [TestMethod]
        public void Test_PriljubljenGumb()
        {
            var gumb = new PriljubljenGumb(5, true);

            Assert.IsFalse(gumb.ZBesedilom);
            Assert.AreEqual(string.Empty, gumb.Razred);
            Assert.AreEqual(new PriljubljenGumb(5, true, false, ""), gumb);
        }

        // ---------- Kontrolerja ----------

        private sealed class LazniPriljubljeni : IPriljubljeniService
        {
            public RezultatPriljubljenega Rezultat { get; set; } =
                new(IzidPriljubljenega.Uspeh, "V redu.", new SportniProstor { Id = 5, Naziv = "Lent" });
            public (string Uporabnik, int ProstorId)? Prejeto { get; private set; }

            public Task<IReadOnlyList<SportniProstor>> SeznamAsync(string uporabnikId)
            {
                Prejeto = (uporabnikId, 0);
                return Task.FromResult<IReadOnlyList<SportniProstor>>([new SportniProstor { Id = 5, Naziv = "Lent" }]);
            }

            public Task<IReadOnlySet<int>> IdjiAsync(string uporabnikId) => Task.FromResult<IReadOnlySet<int>>(new HashSet<int> { 5 });

            public Task<RezultatPriljubljenega> DodajAsync(string uporabnikId, int prostorId)
            {
                Prejeto = (uporabnikId, prostorId);
                return Task.FromResult(Rezultat);
            }

            public Task<RezultatPriljubljenega> OdstraniAsync(string uporabnikId, int prostorId)
            {
                Prejeto = (uporabnikId, prostorId);
                return Task.FromResult(Rezultat);
            }
        }

        private sealed class LokalniUrl : IUrlHelper
        {
            public ActionContext ActionContext { get; } = new();
            public string? Action(UrlActionContext actionContext) => null;
            public string? Content(string? contentPath) => contentPath;
            public bool IsLocalUrl(string? url) => url is not null && url.StartsWith('/') && !url.StartsWith("//");
            public string? Link(string? routeName, object? values) => null;
            public string? RouteUrl(UrlRouteContext routeContext) => null;
        }

        private static HttpContext Http(string? id = "ana") => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(id is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id)], "Test"))
        };

        private static PriljubljeniController Kontroler(LazniPriljubljeni priljubljeni, string? id = "ana")
        {
            var http = Http(id);
            return new PriljubljeniController(priljubljeni)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider()),
                Url = new LokalniUrl()
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoZaPrijavljene()
        {
            Assert.IsNotNull(typeof(PriljubljeniController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.IsNotNull(typeof(PriljubljeniApiController).GetCustomAttribute<AuthorizeAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var priljubljeni = new LazniPriljubljeni();

            var model = (IReadOnlyList<SportniProstor>)((ViewResult)await Kontroler(priljubljeni).Index()).Model!;

            Assert.AreEqual("Lent", model.Single().Naziv);
            Assert.AreEqual("ana", priljubljeni.Prejeto!.Value.Uporabnik);
        }

        [TestMethod]
        public async Task Test_Kontroler_DodajZVrnitvijo()
        {
            var priljubljeni = new LazniPriljubljeni();
            var kontroler = Kontroler(priljubljeni);

            var rezultat = await kontroler.Dodaj(5, "/Prostori?mesto=Maribor") as LocalRedirectResult;

            Assert.AreEqual("/Prostori?mesto=Maribor", rezultat!.Url);
            Assert.AreEqual("V redu.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual(("ana", 5), priljubljeni.Prejeto!.Value);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("https://zlonamerno.si")]
        public async Task Test_Kontroler_OdstraniBrezLokalneVrnitve(string? returnUrl)
        {
            var kontroler = Kontroler(new LazniPriljubljeni());

            var rezultat = await kontroler.Odstrani(5, returnUrl) as RedirectToActionResult;

            Assert.AreEqual("Index", rezultat!.ActionName);
        }

        [TestMethod]
        public async Task Test_Kontroler_ZeObstajaPreusmeri()
        {
            var priljubljeni = new LazniPriljubljeni { Rezultat = new(IzidPriljubljenega.ZeObstaja, "Že med priljubljenimi.") };
            var kontroler = Kontroler(priljubljeni);

            Assert.IsInstanceOfType<LocalRedirectResult>(await kontroler.Dodaj(5, "/Prostori"));
            Assert.AreEqual("Že med priljubljenimi.", kontroler.TempData[RacunController.KljucSporocila]);
        }

        [TestMethod]
        public async Task Test_Kontroler_NiNajden()
        {
            var priljubljeni = new LazniPriljubljeni { Rezultat = new(IzidPriljubljenega.NiNajden, "Ni.") };

            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(priljubljeni).Dodaj(5, null));
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(priljubljeni).Odstrani(5, null));
        }

        [TestMethod]
        public async Task Test_Kontroler_BrezIdentitete()
        {
            var priljubljeni = new LazniPriljubljeni();

            await Kontroler(priljubljeni, null).Index();

            Assert.AreEqual(string.Empty, priljubljeni.Prejeto!.Value.Uporabnik);
        }

        private static PriljubljeniApiController Api(LazniPriljubljeni priljubljeni, string? id = "ana") => new(priljubljeni)
        {
            ControllerContext = new ControllerContext { HttpContext = Http(id) }
        };

        private static void PreveriNapako(IActionResult? rezultat, int status, string naslov)
        {
            var objekt = (ObjectResult)rezultat!;
            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual(naslov, ((ProblemDetails)objekt.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_Seznam()
        {
            var priljubljeni = new LazniPriljubljeni();

            var ok = (OkObjectResult)(await Api(priljubljeni).Seznam()).Result!;

            Assert.AreEqual("Lent", ((IReadOnlyList<ProstorDto>)ok.Value!).Single().Naziv);
        }

        [TestMethod]
        public async Task Test_Api_Dodaj()
        {
            var priljubljeni = new LazniPriljubljeni();

            var created = (CreatedResult)(await Api(priljubljeni).Dodaj(5)).Result!;

            Assert.AreEqual("/api/priljubljeni/5", created.Location);
            Assert.AreEqual(5, ((ProstorDto)created.Value!).Id);

            priljubljeni.Rezultat = new(IzidPriljubljenega.ZeObstaja, "Že.");
            PreveriNapako((await Api(priljubljeni).Dodaj(5)).Result, 409, "Že.");

            priljubljeni.Rezultat = new(IzidPriljubljenega.NiNajden, "Ni.");
            PreveriNapako((await Api(priljubljeni).Dodaj(5)).Result, 404, "Ni.");
        }

        [TestMethod]
        public async Task Test_Api_Odstrani()
        {
            var priljubljeni = new LazniPriljubljeni();

            Assert.IsInstanceOfType<NoContentResult>(await Api(priljubljeni).Odstrani(5));

            priljubljeni.Rezultat = new(IzidPriljubljenega.NiNajden, PriljubljeniService.NiMedPriljubljenimi);
            PreveriNapako(await Api(priljubljeni, null).Odstrani(5), 404, PriljubljeniService.NiMedPriljubljenimi);
            Assert.AreEqual((string.Empty, 5), priljubljeni.Prejeto!.Value);
        }
    }
}
