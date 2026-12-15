using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class ApiKontrolerjiTests
    {
        private sealed class LaznoIskanje : IProstorService
        {
            public SportniProstor? Najden { get; set; } = LaznoUpravljanjeProstorov.Prostor;
            public IskanjeProstorov? PrejetiPogoji { get; private set; }

            public Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje)
            {
                PrejetiPogoji = iskanje;
                return Task.FromResult<IReadOnlyList<SportniProstor>>([LaznoUpravljanjeProstorov.Prostor]);
            }

            public Task<SportniProstor?> PridobiAsync(int id) => Task.FromResult(Najden);

            public Task<IReadOnlyList<string>> PridobiMestaAsync() => Task.FromResult<IReadOnlyList<string>>([]);

            public Task<RazpolozljivostProstora> PridobiRazpolozljivostAsync(SportniProstor prostor) =>
                throw new NotSupportedException();
        }

        private sealed class LazniUporabniki : IUporabnikiService
        {
            public bool Deaktiviran { get; set; }
            public ProfilViewModel? Profil { get; set; } = new()
            {
                Email = "marko@demo.si",
                Ime = "Marko",
                Priimek = "Kranjc",
                VlogeUporabnika = [Vloge.Upravljalec]
            };
            public string? ZahtevaniId { get; private set; }

            public Task<RezultatRegistracije> RegistrirajAsync(RegistracijaViewModel podatki) =>
                throw new NotSupportedException();

            public Task<ProfilViewModel?> PridobiProfilAsync(string uporabnikId)
            {
                ZahtevaniId = uporabnikId;
                return Task.FromResult(Profil);
            }

            public Task<IdentityResult?> PosodobiProfilAsync(string uporabnikId, ProfilViewModel podatki) =>
                throw new NotSupportedException();

            public Task<bool> JeDeaktiviranAsync(string email) => Task.FromResult(Deaktiviran);
        }

        private sealed class LaznaPrijava : IPrijavaService
        {
            public IdentitySignInResult Rezultat { get; set; } = IdentitySignInResult.Success;
            public bool Odjavljen { get; private set; }

            public Task<IdentitySignInResult> PrijaviZGeslomAsync(string email, string geslo, bool zapomniSi) =>
                Task.FromResult(Rezultat);

            public Task PrijaviAsync(ApplicationUser uporabnik) => Task.CompletedTask;

            public Task OdjaviAsync()
            {
                Odjavljen = true;
                return Task.CompletedTask;
            }
        }

        private static ControllerContext Kontekst(string? uporabnikId = "marko")
        {
            var identiteta = uporabnikId is null
                ? new ClaimsIdentity()
                : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, uporabnikId)], "Test");
            return new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identiteta) } };
        }

        private static ProstoriApiController Prostori(LaznoIskanje iskanje, LaznoUpravljanjeProstorov upravljanje) =>
            new(iskanje, upravljanje) { ControllerContext = Kontekst() };

        private static int? Status(IActionResult? rezultat) => (rezultat as ObjectResult)?.StatusCode;

        // ---------- /api/prostori ----------

        [TestMethod]
        [DataRow(nameof(ProstoriApiController.Ustvari))]
        [DataRow(nameof(ProstoriApiController.Posodobi))]
        [DataRow(nameof(ProstoriApiController.Izbrisi))]
        public void Test_ProstoriApi_SpreminjanjeSamoZaUpravljalce(string metoda)
        {
            var avtorizacija = typeof(ProstoriApiController).GetMethod(metoda)!.GetCustomAttribute<AuthorizeAttribute>();

            Assert.AreEqual("Upravljalec,Administrator", avtorizacija?.Roles);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Seznam_BrezPogojev()
        {
            var iskanje = new LaznoIskanje();

            var rezultat = await Prostori(iskanje, new LaznoUpravljanjeProstorov()).Seznam(null!);

            var seznam = (rezultat.Result as OkObjectResult)?.Value as List<ProstorDto>;
            Assert.AreEqual("Telovadnica Tabor", seznam?.Single().Naziv);
            Assert.IsNotNull(iskanje.PrejetiPogoji);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Seznam_PosredujePogoje()
        {
            var iskanje = new LaznoIskanje();
            var pogoji = new IskanjeProstorov { Mesto = "Maribor" };

            await Prostori(iskanje, new LaznoUpravljanjeProstorov()).Seznam(pogoji);

            Assert.AreSame(pogoji, iskanje.PrejetiPogoji);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Podrobnosti()
        {
            var rezultat = await Prostori(new LaznoIskanje(), new LaznoUpravljanjeProstorov()).Podrobnosti(5);

            Assert.AreEqual(5, ((rezultat.Result as OkObjectResult)?.Value as ProstorDto)?.Id);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Podrobnosti_Neobstojec_404()
        {
            var rezultat = await Prostori(new LaznoIskanje { Najden = null }, new LaznoUpravljanjeProstorov()).Podrobnosti(9);

            var napaka = (rezultat.Result as NotFoundObjectResult)?.Value as ProblemDetails;
            Assert.AreEqual(404, napaka?.Status);
            Assert.AreEqual("Prostor ne obstaja.", napaka?.Title);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Ustvari_201()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();
            var podatki = new ProstorPodatki { Naziv = "Nova" };

            var rezultat = await Prostori(new LaznoIskanje(), upravljanje).Ustvari(podatki);

            var ustvarjen = rezultat.Result as CreatedAtActionResult;
            Assert.AreEqual(nameof(ProstoriApiController.Podrobnosti), ustvarjen?.ActionName);
            Assert.AreEqual(5, ustvarjen?.RouteValues?["id"]);
            Assert.AreEqual(5, (ustvarjen?.Value as ProstorDto)?.Id);
            Assert.AreSame(podatki, upravljanje.PrejetiPodatki);
            Assert.AreEqual("marko", upravljanje.PrejetiIzvajalec?.Id);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Posodobi_200()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();

            var rezultat = await Prostori(new LaznoIskanje(), upravljanje).Posodobi(5, new ProstorPodatki());

            Assert.AreEqual(5, ((rezultat.Result as OkObjectResult)?.Value as ProstorDto)?.Id);
            Assert.AreEqual(5, upravljanje.PrejetiId);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Posodobi_Neuspehi()
        {
            var upravljanje = new LaznoUpravljanjeProstorov { Rezultat = RezultatProstora.Neobstojec };
            var controller = Prostori(new LaznoIskanje(), upravljanje);

            Assert.AreEqual(404, Status((await controller.Posodobi(9, new ProstorPodatki())).Result));

            upravljanje.Rezultat = RezultatProstora.Tuj;
            var prepovedano = (await controller.Posodobi(5, new ProstorPodatki())).Result as ObjectResult;
            Assert.AreEqual(403, prepovedano?.StatusCode);
            Assert.AreEqual("Ta prostor upravlja drug upravljalec.", (prepovedano?.Value as ProblemDetails)?.Title);
        }

        [TestMethod]
        public async Task Test_ProstoriApi_Izbrisi()
        {
            var upravljanje = new LaznoUpravljanjeProstorov();
            var controller = Prostori(new LaznoIskanje(), upravljanje);

            Assert.IsInstanceOfType<NoContentResult>(await controller.Izbrisi(5));

            upravljanje.Rezultat = new RezultatProstora(IzidProstora.Konflikt, Sporocilo: "Ima rezervacije.");
            Assert.AreEqual(409, Status(await controller.Izbrisi(5)));
        }

        // ---------- /api/racun ----------

        private static RacunApiController Racun(LazniUporabniki uporabniki, LaznaPrijava prijava, string? id = "marko") =>
            new(uporabniki, prijava) { ControllerContext = Kontekst(id) };

        private static PrijavaApiZahteva Zahteva() => new() { Email = "marko@demo.si", Geslo = "Demo1234" };

        [TestMethod]
        public async Task Test_RacunApi_Prijava_Uspeh()
        {
            var rezultat = await Racun(new LazniUporabniki(), new LaznaPrijava()).Prijava(Zahteva());

            var odgovor = (rezultat.Result as OkObjectResult)?.Value as PrijavaApiOdgovor;
            Assert.AreEqual(new PrijavaApiOdgovor("Prijava je uspela.", "marko@demo.si"), odgovor);
        }

        [TestMethod]
        public async Task Test_RacunApi_Prijava_Deaktiviran_403()
        {
            var rezultat = await Racun(new LazniUporabniki { Deaktiviran = true }, new LaznaPrijava()).Prijava(Zahteva());

            Assert.AreEqual(403, Status(rezultat.Result));
        }

        [TestMethod]
        public async Task Test_RacunApi_Prijava_NapacnoGeslo_401()
        {
            var prijava = new LaznaPrijava { Rezultat = IdentitySignInResult.Failed };

            var rezultat = await Racun(new LazniUporabniki(), prijava).Prijava(Zahteva());

            var napaka = (rezultat.Result as UnauthorizedObjectResult)?.Value as ProblemDetails;
            Assert.AreEqual("Napačen e-poštni naslov ali geslo.", napaka?.Title);
        }

        [TestMethod]
        public async Task Test_RacunApi_Prijava_Zaklenjen_401()
        {
            var prijava = new LaznaPrijava { Rezultat = IdentitySignInResult.LockedOut };

            var rezultat = await Racun(new LazniUporabniki(), prijava).Prijava(Zahteva());

            StringAssert.Contains(((rezultat.Result as ObjectResult)?.Value as ProblemDetails)?.Title, "zaklenjen");
        }

        [TestMethod]
        public async Task Test_RacunApi_Odjava_204()
        {
            var prijava = new LaznaPrijava();

            Assert.IsInstanceOfType<NoContentResult>(await Racun(new LazniUporabniki(), prijava).Odjava());
            Assert.IsTrue(prijava.Odjavljen);
        }

        [TestMethod]
        public async Task Test_RacunApi_Jaz()
        {
            var uporabniki = new LazniUporabniki();

            var rezultat = await Racun(uporabniki, new LaznaPrijava()).Jaz();

            var jaz = (rezultat.Result as OkObjectResult)?.Value as UporabnikDto;
            Assert.AreEqual("marko@demo.si", jaz?.Email);
            Assert.AreEqual("Marko", jaz?.Ime);
            Assert.AreEqual("Kranjc", jaz?.Priimek);
            CollectionAssert.AreEqual(new[] { Vloge.Upravljalec }, jaz?.Vloge.ToArray());
            Assert.AreEqual("marko", uporabniki.ZahtevaniId);
        }

        [TestMethod]
        public async Task Test_RacunApi_Jaz_BrezUporabnika_404()
        {
            var uporabniki = new LazniUporabniki { Profil = null };

            var rezultat = await Racun(uporabniki, new LaznaPrijava(), id: null).Jaz();

            Assert.AreEqual(404, Status(rezultat.Result));
            Assert.AreEqual(string.Empty, uporabniki.ZahtevaniId);
        }

        [TestMethod]
        public void Test_RacunApi_JazZahtevaPrijavo()
        {
            Assert.IsNotNull(typeof(RacunApiController).GetMethod(nameof(RacunApiController.Jaz))!
                .GetCustomAttribute<AuthorizeAttribute>());
        }
    }
}
