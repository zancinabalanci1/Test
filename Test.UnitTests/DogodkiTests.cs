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
    // Prijave in organizacija javnih dogodkov (US-37).
    [TestClass]
    public sealed class DogodkiTests
    {
        private static readonly DateTime T0 = new(2026, 12, 15, 10, 0, 0);
        private static readonly DateTime Turnir = new(2026, 12, 20, 18, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Ana = new("ana", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);
        private static readonly Izvajalec Anonimen = new(string.Empty, false);

        private static DogodkiService Service(TestnaBaza baza, DateTime? cas = null) => new(baza.Kontekst, new FiksniCas(cas ?? T0));

        private static void Uporabniki(TestnaBaza baza)
        {
            baza.Kontekst.Users.AddRange(
                new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana", Priimek = "Novak" },
                new ApplicationUser { Id = "marko", UserName = "marko", Email = "marko@demo.si", Ime = "Marko", Priimek = "Kranjc" },
                new ApplicationUser { Id = "luka", UserName = "luka", Email = "luka@demo.si", Ime = "Luka", Priimek = "Horvat" });
            baza.Kontekst.SaveChanges();
        }

        private static DogodekPodatki P(DateTime zacetek, bool objavi = true, int? najvec = 2, string naziv = "Turnir v badmintonu") => new()
        {
            Naziv = "  " + naziv + " ", Opis = " Rekreativni turnir za vse. ", Lokacija = " Dvorana Lent ", Zacetek = zacetek, NajvecUdelezencev = najvec, Objavi = objavi
        };

        private static async Task<int> Ustvari(TestnaBaza baza, DogodekPodatki podatki) =>
            (await Service(baza).UstvariAsync("marko", podatki)).Dogodek!.Id;

        // ---------- Ustvarjanje in objava ----------

        [TestMethod]
        public async Task Test_Ustvari()
        {
            using var baza = new TestnaBaza();
            Uporabniki(baza);
            var service = Service(baza);

            var osnutek = await service.UstvariAsync("marko", P(Turnir, objavi: false));
            Assert.AreEqual(IzidDogodka.Uspeh, osnutek.Izid);
            Assert.AreEqual(
                new DogodekDto(osnutek.Dogodek!.Id, "Turnir v badmintonu", "Rekreativni turnir za vse.", "Dvorana Lent", Turnir, 2, 0, 2, false, "Marko Kranjc", true, false),
                osnutek.Dogodek);

            Assert.IsTrue((await service.UstvariAsync("marko", P(Turnir))).Dogodek!.Objavljen);

            var preteklost = await service.UstvariAsync("marko", P(T0));
            Assert.AreEqual(IzidDogodka.Neveljavno, preteklost.Izid);
            Assert.AreEqual(DogodkiService.VPreteklosti, preteklost.Sporocilo);
            Assert.HasCount(2, baza.Kontekst.Dogodki.ToList());

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.UstvariAsync("marko", null!));
        }

        [TestMethod]
        public async Task Test_Objavi()
        {
            using var baza = new TestnaBaza();
            Uporabniki(baza);
            var osnutek = await Ustvari(baza, P(Turnir, objavi: false));
            var objavljen = await Ustvari(baza, P(Turnir));
            var service = Service(baza);

            Assert.AreEqual(IzidDogodka.NiNajden, (await service.ObjaviAsync(osnutek, Ana)).Izid);
            Assert.AreEqual(IzidDogodka.NiNajden, (await service.ObjaviAsync(999, Marko)).Izid);
            var tuj = await service.ObjaviAsync(objavljen, Luka);
            Assert.AreEqual(IzidDogodka.Prepovedano, tuj.Izid);
            Assert.AreEqual(DogodkiService.TujDogodek, tuj.Sporocilo);

            var objava = await service.ObjaviAsync(osnutek, Marko);
            Assert.AreEqual(IzidDogodka.Uspeh, objava.Izid);
            Assert.IsTrue(objava.Dogodek!.Objavljen);
            var ponovno = await service.ObjaviAsync(osnutek, Admin);
            Assert.AreEqual(IzidDogodka.Konflikt, ponovno.Izid);
            Assert.AreEqual(DogodkiService.ZeObjavljen, ponovno.Sporocilo);

            var pozen = await Ustvari(baza, P(Turnir, objavi: false));
            var minil = await Service(baza, Turnir).ObjaviAsync(pozen, Marko);
            Assert.AreEqual(IzidDogodka.Neveljavno, minil.Izid);
            Assert.AreEqual(DogodkiService.ZeMinil, minil.Sporocilo);
        }

        // ---------- Vidnost ----------

        [TestMethod]
        public async Task Test_VidnostInSeznami()
        {
            using var baza = new TestnaBaza();
            Uporabniki(baza);
            var osnutek = await Ustvari(baza, P(Turnir, objavi: false, naziv: "Osnutek"));
            var kasneje = await Ustvari(baza, P(Turnir.AddDays(3), naziv: "Kasneje"));
            var prej = await Ustvari(baza, P(Turnir.AddDays(1), naziv: "Prej"));
            var service = Service(baza);

            CollectionAssert.AreEqual(new[] { "Prej", "Kasneje" }, (await service.JavniAsync("ana")).Select(d => d.Naziv).ToArray());
            CollectionAssert.AreEqual(new[] { "Kasneje" }, (await Service(baza, Turnir.AddDays(2)).JavniAsync(string.Empty)).Select(d => d.Naziv).ToArray());
            Assert.IsEmpty(await Service(baza, Turnir.AddDays(5)).JavniAsync("ana"));
            CollectionAssert.AreEqual(new[] { "Osnutek", "Prej", "Kasneje" }, (await service.MojiAsync("marko")).Select(d => d.Naziv).ToArray());
            Assert.IsEmpty(await service.MojiAsync("ana"));

            var tujOsnutek = await service.PodrobnostiAsync(osnutek, Ana);
            Assert.AreEqual(IzidDogodka.NiNajden, tujOsnutek.Izid);
            Assert.AreEqual(DogodkiService.NeobstojecDogodek, tujOsnutek.Sporocilo);
            Assert.AreEqual(IzidDogodka.NiNajden, (await service.PodrobnostiAsync(999, Marko)).Izid);

            var organizator = await service.PodrobnostiAsync(osnutek, Marko);
            Assert.AreEqual("Osnutek", organizator.Dogodek!.Naziv);
            Assert.IsEmpty(organizator.Udelezenci!);
            Assert.IsNotNull((await service.PodrobnostiAsync(osnutek, Admin)).Udelezenci);

            var javno = await service.PodrobnostiAsync(prej, Anonimen);
            Assert.AreEqual(IzidDogodka.Uspeh, javno.Izid);
            Assert.IsNull(javno.Udelezenci);
            Assert.IsFalse(javno.Dogodek!.SemOrganizator);
        }

        // ---------- Prijava in odjava ----------

        [TestMethod]
        public async Task Test_PrijavaInSeznamUdelezencev()
        {
            using var baza = new TestnaBaza();
            Uporabniki(baza);
            var id = await Ustvari(baza, P(Turnir));
            var osnutek = await Ustvari(baza, P(Turnir, objavi: false));

            var ana = await Service(baza).PrijaviAsync(id, "ana");
            Assert.AreEqual(IzidDogodka.Uspeh, ana.Izid);
            Assert.IsTrue(ana.Dogodek!.SemPrijavljen);
            Assert.AreEqual(1, ana.Dogodek.Prijavljenih);
            Assert.AreEqual(1, ana.Dogodek.ProstihMest);

            var ponovno = await Service(baza).PrijaviAsync(id, "ana");
            Assert.AreEqual(IzidDogodka.Konflikt, ponovno.Izid);
            Assert.AreEqual(DogodkiService.ZePrijavljen, ponovno.Sporocilo);
            var svoj = await Service(baza).PrijaviAsync(id, "marko");
            Assert.AreEqual(IzidDogodka.Neveljavno, svoj.Izid);
            Assert.AreEqual(DogodkiService.SvojDogodek, svoj.Sporocilo);

            Assert.AreEqual(IzidDogodka.Uspeh, (await Service(baza, T0.AddHours(1)).PrijaviAsync(id, "luka")).Izid);
            var zaseden = await Service(baza).PrijaviAsync(id, "maja");
            Assert.AreEqual(IzidDogodka.Konflikt, zaseden.Izid);
            Assert.AreEqual(DogodkiService.Zaseden, zaseden.Sporocilo);

            Assert.AreEqual(IzidDogodka.NiNajden, (await Service(baza).PrijaviAsync(osnutek, "ana")).Izid);
            Assert.AreEqual(IzidDogodka.NiNajden, (await Service(baza).PrijaviAsync(999, "ana")).Izid);
            var minil = await Service(baza, Turnir).PrijaviAsync(id, "maja");
            Assert.AreEqual(IzidDogodka.Neveljavno, minil.Izid);
            Assert.AreEqual(DogodkiService.ZeMinil, minil.Sporocilo);

            var seznam = await Service(baza).UdelezenciAsync(id, Marko);
            Assert.AreEqual(IzidDogodka.Uspeh, seznam.Izid);
            CollectionAssert.AreEqual(
                new[] { new UdelezenecDto("Ana Novak", "ana@demo.si", T0), new UdelezenecDto("Luka Horvat", "luka@demo.si", T0.AddHours(1)) },
                seznam.Udelezenci!.ToArray());
            Assert.HasCount(2, (await Service(baza).PodrobnostiAsync(id, Admin)).Udelezenci!);

            var tuj = await Service(baza).UdelezenciAsync(id, Ana);
            Assert.AreEqual(IzidDogodka.Prepovedano, tuj.Izid);
            Assert.IsNull(tuj.Udelezenci);
            Assert.AreEqual(IzidDogodka.NiNajden, (await Service(baza).UdelezenciAsync(osnutek, Ana)).Izid);
            Assert.AreEqual(IzidDogodka.NiNajden, (await Service(baza).UdelezenciAsync(999, Admin)).Izid);
        }

        [TestMethod]
        public async Task Test_BrezOmejitveInNeznanUporabnik()
        {
            using var baza = new TestnaBaza();
            Uporabniki(baza);
            var id = (await Service(baza).UstvariAsync("izbrisan", P(Turnir, najvec: null))).Dogodek!.Id;

            var prijava = (await Service(baza).PrijaviAsync(id, "brez-racuna")).Dogodek!;
            Assert.IsNull(prijava.ProstihMest);
            Assert.AreEqual(DogodkiService.NeznanUporabnik, prijava.Organizator);

            var udelezenec = (await Service(baza).UdelezenciAsync(id, Admin)).Udelezenci!.Single();
            Assert.AreEqual(new UdelezenecDto(DogodkiService.NeznanUporabnik, null, T0), udelezenec);
        }

        [TestMethod]
        public async Task Test_Odjava()
        {
            using var baza = new TestnaBaza();
            Uporabniki(baza);
            var id = await Ustvari(baza, P(Turnir));
            var osnutek = await Ustvari(baza, P(Turnir, objavi: false));
            await Service(baza).PrijaviAsync(id, "ana");
            await Service(baza).PrijaviAsync(id, "luka");

            var minil = await Service(baza, Turnir).OdjaviAsync(id, "luka");
            Assert.AreEqual(IzidDogodka.Neveljavno, minil.Izid);
            Assert.AreEqual(DogodkiService.ZeMinil, minil.Sporocilo);

            var odjava = await Service(baza).OdjaviAsync(id, "ana");
            Assert.AreEqual(IzidDogodka.Uspeh, odjava.Izid);
            Assert.IsFalse(odjava.Dogodek!.SemPrijavljen);
            Assert.AreEqual(1, odjava.Dogodek.Prijavljenih);
            Assert.HasCount(1, baza.Kontekst.PrijaveNaDogodke.ToList());

            var niPrijave = await Service(baza).OdjaviAsync(id, "ana");
            Assert.AreEqual(IzidDogodka.NiNajden, niPrijave.Izid);
            Assert.AreEqual(DogodkiService.NiPrijave, niPrijave.Sporocilo);
            Assert.AreEqual(DogodkiService.NeobstojecDogodek, (await Service(baza).OdjaviAsync(999, "ana")).Sporocilo);
            Assert.AreEqual(IzidDogodka.NiNajden, (await Service(baza).OdjaviAsync(osnutek, "ana")).Izid);
        }

        // ---------- Kontrolerja ----------

        private sealed class LazniDogodki : IDogodkiService
        {
            public static readonly DogodekDto Dogodek = new(5, "Turnir", "Opis", "Lent", Turnir, null, 0, null, true, "Marko Kranjc", false, false);
            public static readonly IReadOnlyList<DogodekDto> Seznam = [Dogodek];
            public static readonly IReadOnlyList<UdelezenecDto> Udelezenci = [new UdelezenecDto("Ana Novak", "ana@demo.si", T0)];

            public RezultatDogodka Rezultat { get; set; } = new(IzidDogodka.Uspeh, Dogodek: Dogodek, Udelezenci: Udelezenci);
            public string? Uporabnik { get; private set; }

            public Task<IReadOnlyList<DogodekDto>> JavniAsync(string uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Seznam);
            }

            public Task<IReadOnlyList<DogodekDto>> MojiAsync(string organizatorId)
            {
                Uporabnik = organizatorId;
                return Task.FromResult(Seznam);
            }

            public Task<RezultatDogodka> PodrobnostiAsync(int id, Izvajalec kdo) => Task.FromResult(Rezultat);

            public Task<RezultatDogodka> UstvariAsync(string organizatorId, DogodekPodatki podatki) => Task.FromResult(Rezultat);

            public Task<RezultatDogodka> ObjaviAsync(int id, Izvajalec kdo) => Task.FromResult(Rezultat);

            public Task<RezultatDogodka> PrijaviAsync(int id, string uporabnikId) => Task.FromResult(Rezultat);

            public Task<RezultatDogodka> OdjaviAsync(int id, string uporabnikId) => Task.FromResult(Rezultat);

            public Task<RezultatDogodka> UdelezenciAsync(int id, Izvajalec kdo) => Task.FromResult(Rezultat);
        }

        private static LazniDogodki Lazni(IzidDogodka izid, string? sporocilo = null) => new() { Rezultat = new RezultatDogodka(izid, sporocilo) };

        private static ControllerContext Kontekst() => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ana")], "Test"))
            }
        };

        private static DogodkiController Kontroler(LazniDogodki service)
        {
            var kontekst = Kontekst();
            return new DogodkiController(service)
            {
                ControllerContext = kontekst,
                TempData = new TempDataDictionary(kontekst.HttpContext, new PrazenTempDataProvider())
            };
        }

        private static DogodkiApiController Api(LazniDogodki service) => new(service) { ControllerContext = Kontekst() };

        [TestMethod]
        public void Test_Avtorizacija()
        {
            Assert.IsNotNull(typeof(DogodkiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).SingleOrDefault());
            Assert.IsNotNull(typeof(DogodkiApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).SingleOrDefault());
            foreach (var akcija in new[] { nameof(DogodkiController.Index), nameof(DogodkiController.Podrobnosti) })
            {
                Assert.IsTrue(typeof(DogodkiController).GetMethods().Where(m => m.Name == akcija).All(m => m.IsDefined(typeof(AllowAnonymousAttribute), false)));
            }

            foreach (var akcija in new[] { nameof(DogodkiApiController.Javni), nameof(DogodkiApiController.Podrobnosti) })
            {
                Assert.IsTrue(typeof(DogodkiApiController).GetMethod(akcija)!.IsDefined(typeof(AllowAnonymousAttribute), false));
            }
        }

        [TestMethod]
        public async Task Test_Kontroler_Seznami()
        {
            var service = new LazniDogodki();
            Assert.AreSame(LazniDogodki.Seznam, ((ViewResult)await Kontroler(service).Index()).Model);
            Assert.AreEqual("ana", service.Uporabnik);
            Assert.AreSame(LazniDogodki.Seznam, ((ViewResult)await Kontroler(service).Moji()).Model);

            var podrobnosti = (DogodekViewModel)((ViewResult)await Kontroler(service).Podrobnosti(5)).Model!;
            Assert.AreSame(LazniDogodki.Dogodek, podrobnosti.Dogodek);
            Assert.AreSame(LazniDogodki.Udelezenci, podrobnosti.Udelezenci);
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(Lazni(IzidDogodka.NiNajden)).Podrobnosti(5));
            Assert.IsInstanceOfType<DogodekPodatki>(((ViewResult)Kontroler(service).Nov()).Model);
        }

        [TestMethod]
        public async Task Test_Kontroler_Nov()
        {
            var neveljaven = Kontroler(new LazniDogodki());
            neveljaven.ModelState.AddModelError("Naziv", "Vnesite naziv dogodka.");
            var podatki = new DogodekPodatki();
            Assert.AreSame(podatki, ((ViewResult)await neveljaven.Nov(podatki)).Model);

            var preteklost = Kontroler(Lazni(IzidDogodka.Neveljavno, DogodkiService.VPreteklosti));
            Assert.AreSame(podatki, ((ViewResult)await preteklost.Nov(podatki)).Model);
            Assert.AreEqual(DogodkiService.VPreteklosti, preteklost.ModelState[nameof(DogodekPodatki.Zacetek)]!.Errors.Single().ErrorMessage);

            var osnutek = Kontroler(new LazniDogodki());
            var preusmeritev = (RedirectToActionResult)await osnutek.Nov(new DogodekPodatki());
            Assert.AreEqual(nameof(DogodkiController.Podrobnosti), preusmeritev.ActionName);
            Assert.AreEqual(5, preusmeritev.RouteValues!["id"]);
            StringAssert.Contains((string)osnutek.TempData[DogodkiController.KljucSporocila]!, "osnutek");

            var objava = Kontroler(new LazniDogodki());
            await objava.Nov(new DogodekPodatki { Objavi = true });
            StringAssert.Contains((string)objava.TempData[DogodkiController.KljucSporocila]!, "objavljen");
        }

        [TestMethod]
        public async Task Test_Kontroler_Akcije()
        {
            var uspeh = Kontroler(new LazniDogodki());
            var nazaj = (RedirectToActionResult)await uspeh.Prijava(5);
            Assert.AreEqual(nameof(DogodkiController.Podrobnosti), nazaj.ActionName);
            Assert.AreEqual(5, nazaj.RouteValues!["id"]);
            Assert.AreEqual("Uspešno ste se prijavili na dogodek.", uspeh.TempData[DogodkiController.KljucSporocila]);

            var odjava = Kontroler(new LazniDogodki());
            await odjava.Odjava(5);
            Assert.AreEqual("Odjavili ste se z dogodka.", odjava.TempData[DogodkiController.KljucSporocila]);

            var objava = Kontroler(new LazniDogodki());
            await objava.Objavi(5);
            StringAssert.Contains((string)objava.TempData[DogodkiController.KljucSporocila]!, "objavljen");

            var zaseden = Kontroler(Lazni(IzidDogodka.Konflikt, DogodkiService.Zaseden));
            Assert.IsInstanceOfType<RedirectToActionResult>(await zaseden.Prijava(5));
            Assert.AreEqual(DogodkiService.Zaseden, zaseden.TempData[DogodkiController.KljucNapake]);

            var niPrijave = Kontroler(Lazni(IzidDogodka.NiNajden, DogodkiService.NiPrijave));
            Assert.IsInstanceOfType<RedirectToActionResult>(await niPrijave.Odjava(5));
            Assert.AreEqual(DogodkiService.NiPrijave, niPrijave.TempData[DogodkiController.KljucNapake]);

            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(Lazni(IzidDogodka.NiNajden, DogodkiService.NeobstojecDogodek)).Prijava(5));
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(Lazni(IzidDogodka.Prepovedano)).Objavi(5));
        }

        [TestMethod]
        public async Task Test_Api()
        {
            var service = new LazniDogodki();
            Assert.AreSame(LazniDogodki.Seznam, ((OkObjectResult)(await Api(service).Javni()).Result!).Value);
            Assert.AreSame(LazniDogodki.Seznam, ((OkObjectResult)(await Api(service).Moji()).Result!).Value);
            Assert.AreSame(LazniDogodki.Dogodek, ((OkObjectResult)(await Api(service).Podrobnosti(5)).Result!).Value);
            Assert.AreSame(LazniDogodki.Udelezenci, ((OkObjectResult)(await Api(service).Udelezenci(5)).Result!).Value);
            Assert.AreSame(LazniDogodki.Dogodek, ((OkObjectResult)(await Api(service).Objavi(5)).Result!).Value);
            Assert.AreSame(LazniDogodki.Dogodek, ((OkObjectResult)(await Api(service).Prijavi(5)).Result!).Value);
            Assert.AreSame(LazniDogodki.Dogodek, ((OkObjectResult)(await Api(service).Odjavi(5)).Result!).Value);

            var ustvarjen = (CreatedResult)(await Api(service).Ustvari(new DogodekPodatki())).Result!;
            Assert.AreEqual("/api/dogodki/5", ustvarjen.Location);
            Assert.AreSame(LazniDogodki.Dogodek, ustvarjen.Value);

            static int? Status(ActionResult rezultat) => ((ObjectResult)rezultat).StatusCode;
            Assert.AreEqual(400, Status((await Api(Lazni(IzidDogodka.Neveljavno)).Ustvari(new DogodekPodatki())).Result!));
            Assert.AreEqual(404, Status((await Api(Lazni(IzidDogodka.NiNajden)).Podrobnosti(5)).Result!));
            Assert.AreEqual(403, Status((await Api(Lazni(IzidDogodka.Prepovedano)).Udelezenci(5)).Result!));
            var konflikt = (ObjectResult)(await Api(Lazni(IzidDogodka.Konflikt, DogodkiService.ZePrijavljen)).Prijavi(5)).Result!;
            Assert.AreEqual(409, konflikt.StatusCode);
            Assert.AreEqual(DogodkiService.ZePrijavljen, ((ProblemDetails)konflikt.Value!).Title);
        }
    }
}
