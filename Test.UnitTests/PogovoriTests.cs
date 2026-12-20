using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Neposredno sporočanje med uporabnikom in upravljalcem (US-35).
    [TestClass]
    public sealed class PogovoriTests
    {
        private static readonly DateTime T0 = new(2026, 12, 15, 10, 0, 0);

        private static PogovoriService Service(TestnaBaza baza, DateTime cas) => new(baza.Kontekst, new FiksniCas(cas));

        private static (int Tabor, int Lukov, int Brez) Pripravi(TestnaBaza baza)
        {
            baza.Kontekst.Users.AddRange(
                new ApplicationUser { Id = "ana", UserName = "ana", Email = "ana@demo.si", Ime = "Ana", Priimek = "Novak" },
                new ApplicationUser { Id = "marko", UserName = "marko", Email = "marko@demo.si", Ime = "Marko", Priimek = "Kranjc" },
                new ApplicationUser { Id = "luka", UserName = "luka", Email = "luka@demo.si", Ime = "Luka", Priimek = "Horvat" });
            var tabor = baza.Dodaj("Tabor");
            var lukov = baza.Dodaj("Lukov");
            var brez = baza.Dodaj("Brez upravljalca");
            tabor.UpravljalecId = "marko";
            lukov.UpravljalecId = "luka";
            baza.Kontekst.SaveChanges();
            return (tabor.Id, lukov.Id, brez.Id);
        }

        private static ZacetekPogovora Z(int prostorId, string besedilo) => new() { ProstorId = prostorId, Besedilo = besedilo };

        private static SporociloPodatki S(string besedilo) => new() { Besedilo = besedilo };

        // ---------- Pogovor od začetka do odgovora ----------

        [TestMethod]
        public async Task Test_Pogovor_ZacetekOdgovorInZgodovina()
        {
            using var baza = new TestnaBaza();
            var (tabor, _, _) = Pripravi(baza);

            var zacetek = await Service(baza, T0).ZacniAsync("ana", Z(tabor, "  Ali imate žoge?  "));
            Assert.AreEqual(IzidPogovora.Uspeh, zacetek.Izid);
            Assert.IsTrue(zacetek.Nov);
            var p = zacetek.Pogovor!;
            Assert.AreEqual("Tabor", p.Prostor);
            Assert.AreEqual(tabor, p.ProstorId);
            Assert.AreEqual("Marko Kranjc", p.Sogovornik);
            Assert.IsFalse(p.SemUpravljalec);
            var prvo = new SporociloPogovoraDto(p.Sporocila[0].Id, "Ana Novak", true, "Ali imate žoge?", T0, false);
            CollectionAssert.AreEqual(new[] { prvo }, p.Sporocila.ToArray());
            Assert.AreEqual(prvo, zacetek.Novo);

            Assert.AreEqual(1, await Service(baza, T0).NeprebranihAsync("marko"));
            Assert.AreEqual(0, await Service(baza, T0).NeprebranihAsync("ana"));
            var markovi = await Service(baza, T0).MojiAsync("marko");
            Assert.AreEqual(new PogovorVrstica(p.Id, tabor, "Tabor", "Ana Novak", true, "Ali imate žoge?", T0, 1), markovi.Single());

            // Upravljalec odpre pogovor: prejeto sporočilo je prebrano.
            var t1 = T0.AddMinutes(5);
            var odprt = (await Service(baza, t1).OdpriAsync(p.Id, "marko")).Pogovor!;
            Assert.AreEqual("Ana Novak", odprt.Sogovornik);
            Assert.IsTrue(odprt.SemUpravljalec);
            Assert.IsFalse(odprt.Sporocila[0].Moje);
            Assert.IsTrue(odprt.Sporocila[0].Prebrano);
            Assert.AreEqual(t1, (await baza.Kontekst.SporocilaPogovorov.AsNoTracking().SingleAsync()).Prebrano);
            Assert.AreEqual(0, await Service(baza, t1).NeprebranihAsync("marko"));

            var odgovor = await Service(baza, t1).PosljiAsync(p.Id, "marko", S("Da, imamo 10 žog."));
            Assert.AreEqual(IzidPogovora.Uspeh, odgovor.Izid);
            Assert.AreEqual(new SporociloPogovoraDto(odgovor.Novo!.Id, "Marko Kranjc", true, "Da, imamo 10 žog.", t1, false), odgovor.Novo);

            Assert.AreEqual(1, await Service(baza, t1).NeprebranihAsync("ana"));
            var anini = (await Service(baza, t1).MojiAsync("ana")).Single();
            Assert.AreEqual(new PogovorVrstica(p.Id, tabor, "Tabor", "Marko Kranjc", false, "Da, imamo 10 žog.", t1, 1), anini);

            // Novo sporočilo o istem prostoru nadaljuje obstoječi pogovor; zgodovina ostane shranjena.
            var t2 = T0.AddMinutes(9);
            var nadaljevanje = await Service(baza, t2).ZacniAsync("ana", Z(tabor, "Hvala!"));
            Assert.IsFalse(nadaljevanje.Nov);
            Assert.AreEqual(p.Id, nadaljevanje.Pogovor!.Id);
            CollectionAssert.AreEqual(new[] { "Ali imate žoge?", "Da, imamo 10 žog.", "Hvala!" }, nadaljevanje.Pogovor.Sporocila.Select(s => s.Besedilo).ToArray());
            CollectionAssert.AreEqual(new[] { true, false, true }, nadaljevanje.Pogovor.Sporocila.Select(s => s.Moje).ToArray());
            Assert.IsTrue(nadaljevanje.Pogovor.Sporocila[1].Prebrano);
            Assert.AreEqual(0, await Service(baza, t2).NeprebranihAsync("ana"));
            Assert.AreEqual(1, await baza.Kontekst.Pogovori.CountAsync());
            Assert.AreEqual(t2, (await baza.Kontekst.Pogovori.AsNoTracking().SingleAsync()).ZadnjaAktivnost);
        }

        [TestMethod]
        public async Task Test_Moji_RazvrsceniInLocenPoUdelezencih()
        {
            using var baza = new TestnaBaza();
            var (tabor, lukov, _) = Pripravi(baza);
            await Service(baza, T0).ZacniAsync("ana", Z(tabor, "Prvo"));
            await Service(baza, T0.AddHours(1)).ZacniAsync("ana", Z(lukov, new string('a', 78) + " " + new string('b', 30)));

            var anini = await Service(baza, T0).MojiAsync("ana");
            CollectionAssert.AreEqual(new[] { "Lukov", "Tabor" }, anini.Select(p => p.Prostor).ToArray());
            Assert.AreEqual(new string('a', 78) + "…", anini[0].ZadnjeSporocilo);
            Assert.AreEqual("Luka Horvat", anini[0].Sogovornik);

            Assert.AreEqual("Lukov", (await Service(baza, T0).MojiAsync("luka")).Single().Prostor);
            Assert.AreEqual("Tabor", (await Service(baza, T0).MojiAsync("marko")).Single().Prostor);
            Assert.IsEmpty(await Service(baza, T0).MojiAsync("admin"));
        }

        [TestMethod]
        public void Test_Predogled()
        {
            Assert.AreEqual("Kratko", PogovoriService.Predogled("Kratko"));
            var tocno = new string('x', PogovoriService.DolzinaPredogleda);
            Assert.AreEqual(tocno, PogovoriService.Predogled(tocno));
            var dolgo = PogovoriService.Predogled(new string('y', 200));
            Assert.AreEqual(PogovoriService.DolzinaPredogleda, dolgo.Length);
            Assert.AreEqual('…', dolgo[^1]);
        }

        // ---------- Dostop in napake ----------

        [TestMethod]
        public async Task Test_Dostop_SamoUdelezenca()
        {
            using var baza = new TestnaBaza();
            var (tabor, _, _) = Pripravi(baza);
            var service = Service(baza, T0);
            var id = (await service.ZacniAsync("ana", Z(tabor, "Živijo"))).Pogovor!.Id;

            var tuj = await service.OdpriAsync(id, "luka");
            Assert.AreEqual(IzidPogovora.Prepovedano, tuj.Izid);
            Assert.AreEqual(PogovoriService.TujPogovor, tuj.Sporocilo);
            Assert.IsNull(tuj.Pogovor);
            Assert.AreEqual(IzidPogovora.Prepovedano, (await service.PosljiAsync(id, "luka", S("Vmes"))).Izid);
            Assert.AreEqual(1, await baza.Kontekst.SporocilaPogovorov.CountAsync());

            var ni = await service.OdpriAsync(999, "ana");
            Assert.AreEqual(IzidPogovora.NiNajden, ni.Izid);
            Assert.AreEqual(PogovoriService.NeobstojecPogovor, ni.Sporocilo);
            Assert.AreEqual(IzidPogovora.NiNajden, (await service.PosljiAsync(999, "ana", S("Vmes"))).Izid);
        }

        [TestMethod]
        public async Task Test_Zacni_Napake()
        {
            using var baza = new TestnaBaza();
            var (tabor, _, brez) = Pripravi(baza);
            var service = Service(baza, T0);

            var neobstojec = await service.ZacniAsync("ana", Z(999, "Živijo"));
            Assert.AreEqual(IzidPogovora.NiNajden, neobstojec.Izid);
            Assert.AreEqual("Prostor ne obstaja.", neobstojec.Sporocilo);

            var brezUpravljalca = await service.ZacniAsync("ana", Z(brez, "Živijo"));
            Assert.AreEqual(IzidPogovora.Neveljavno, brezUpravljalca.Izid);
            Assert.AreEqual(PogovoriService.BrezUpravljalca, brezUpravljalca.Sporocilo);

            var svoj = await service.ZacniAsync("marko", Z(tabor, "Živijo"));
            Assert.AreEqual(IzidPogovora.Neveljavno, svoj.Izid);
            Assert.AreEqual(PogovoriService.SvojProstor, svoj.Sporocilo);

            Assert.AreEqual(0, await baza.Kontekst.Pogovori.CountAsync());
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.ZacniAsync("ana", null!));
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PosljiAsync(1, "ana", null!));
        }

        [TestMethod]
        public async Task Test_NeznanUporabnik()
        {
            using var baza = new TestnaBaza();
            Pripravi(baza);
            var prostor = baza.Dodaj("Brez računa");
            prostor.UpravljalecId = "izbrisan";
            baza.Kontekst.SaveChanges();

            var pogovor = (await Service(baza, T0).ZacniAsync("ana", Z(prostor.Id, "Je kdo?"))).Pogovor!;

            Assert.AreEqual(PogovoriService.NeznanUporabnik, pogovor.Sogovornik);
        }

        [TestMethod]
        public void Test_JeUdelezenec()
        {
            var pogovor = new Pogovor { UporabnikId = "ana", UpravljalecId = "marko" };
            Assert.IsTrue(pogovor.JeUdelezenec("ana"));
            Assert.IsTrue(pogovor.JeUdelezenec("marko"));
            Assert.IsFalse(pogovor.JeUdelezenec("luka"));
        }

        // ---------- Kontrolerja ----------

        private sealed class LazniPogovori : IPogovoriService
        {
            public static readonly IReadOnlyList<PogovorVrstica> Seznam = [new PogovorVrstica(1, 2, "Tabor", "Marko Kranjc", false, "Živijo", T0, 0)];
            public static readonly PogovorPodrobno Podrobno = new(7, 2, "Tabor", "Marko Kranjc", false, []);
            public static readonly SporociloPogovoraDto Sporocilo = new(3, "Ana Novak", true, "Živijo", T0, false);

            public RezultatPogovora Rezultat { get; set; } = new(IzidPogovora.Uspeh, Pogovor: Podrobno, Novo: Sporocilo, Nov: true);
            public ZacetekPogovora? Zacetek { get; private set; }
            public string? Uporabnik { get; private set; }

            public Task<IReadOnlyList<PogovorVrstica>> MojiAsync(string uporabnikId)
            {
                Uporabnik = uporabnikId;
                return Task.FromResult(Seznam);
            }

            public Task<int> NeprebranihAsync(string uporabnikId) => Task.FromResult(3);

            public Task<RezultatPogovora> OdpriAsync(int id, string uporabnikId) => Task.FromResult(Rezultat);

            public Task<RezultatPogovora> ZacniAsync(string uporabnikId, ZacetekPogovora podatki)
            {
                Zacetek = podatki;
                return Task.FromResult(Rezultat);
            }

            public Task<RezultatPogovora> PosljiAsync(int id, string uporabnikId, SporociloPodatki podatki) => Task.FromResult(Rezultat);
        }

        private static ControllerContext Kontekst() => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ana")], "Test"))
            }
        };

        private static PogovoriController Kontroler(LazniPogovori service)
        {
            var kontekst = Kontekst();
            return new PogovoriController(service)
            {
                ControllerContext = kontekst,
                TempData = new TempDataDictionary(kontekst.HttpContext, new PrazenTempDataProvider())
            };
        }

        private static PogovoriApiController Api(LazniPogovori service) => new(service) { ControllerContext = Kontekst() };

        private static LazniPogovori Lazni(IzidPogovora izid, string? sporocilo = null) => new() { Rezultat = new RezultatPogovora(izid, sporocilo) };

        [TestMethod]
        public void Test_Kontrolerja_Avtorizacija()
        {
            Assert.IsNull(((AuthorizeAttribute)typeof(PogovoriController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            Assert.IsNull(((AuthorizeAttribute)typeof(PogovoriApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
        }

        [TestMethod]
        public async Task Test_Kontroler_IndexInPogovor()
        {
            var service = new LazniPogovori();
            var seznam = (ViewResult)await Kontroler(service).Index();
            Assert.AreSame(LazniPogovori.Seznam, seznam.Model);
            Assert.AreEqual("ana", service.Uporabnik);

            var pogovor = (ViewResult)await Kontroler(service).Pogovor(7);
            Assert.AreSame(LazniPogovori.Podrobno, ((PogovorViewModel)pogovor.Model!).Pogovor);

            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(Lazni(IzidPogovora.Prepovedano)).Pogovor(7));
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(Lazni(IzidPogovora.NiNajden)).Pogovor(7));
        }

        [TestMethod]
        public async Task Test_Kontroler_Poslji()
        {
            var neveljaven = Kontroler(new LazniPogovori());
            neveljaven.ModelState.AddModelError("Sporocilo.Besedilo", "Vnesite besedilo sporočila.");
            var nazaj = (RedirectToActionResult)await neveljaven.Poslji(7, S(""));
            Assert.AreEqual(nameof(PogovoriController.Pogovor), nazaj.ActionName);
            Assert.AreEqual(7, nazaj.RouteValues!["id"]);
            Assert.AreEqual(PogovoriController.Konec, nazaj.Fragment);
            Assert.AreEqual("Vnesite besedilo sporočila.", neveljaven.TempData[PogovoriController.KljucNapake]);

            var poslano = (RedirectToActionResult)await Kontroler(new LazniPogovori()).Poslji(7, S("Živijo"));
            Assert.AreEqual(nameof(PogovoriController.Pogovor), poslano.ActionName);
            Assert.AreEqual(PogovoriController.Konec, poslano.Fragment);

            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(Lazni(IzidPogovora.Prepovedano)).Poslji(7, S("Živijo")));
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(Lazni(IzidPogovora.NiNajden)).Poslji(7, S("Živijo")));
        }

        [TestMethod]
        public async Task Test_Kontroler_Zacni()
        {
            var neveljaven = Kontroler(new LazniPogovori());
            neveljaven.ModelState.AddModelError("Besedilo", "Vnesite besedilo sporočila.");
            var nazaj = (RedirectToActionResult)await neveljaven.Zacni(2, S(""));
            Assert.AreEqual("Prostori", nazaj.ControllerName);
            Assert.AreEqual(nameof(ProstoriController.Podrobnosti), nazaj.ActionName);
            Assert.AreEqual(2, nazaj.RouteValues!["id"]);
            Assert.AreEqual("Vnesite besedilo sporočila.", neveljaven.TempData[RezervacijeController.KljucNapake]);

            var service = new LazniPogovori();
            var odprt = (RedirectToActionResult)await Kontroler(service).Zacni(2, S("Živijo"));
            Assert.AreEqual(nameof(PogovoriController.Pogovor), odprt.ActionName);
            Assert.AreEqual(7, odprt.RouteValues!["id"]);
            Assert.AreEqual(PogovoriController.Konec, odprt.Fragment);
            Assert.AreEqual(2, service.Zacetek!.ProstorId);
            Assert.AreEqual("Živijo", service.Zacetek.Besedilo);

            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(Lazni(IzidPogovora.NiNajden)).Zacni(2, S("Živijo")));

            var svoj = Kontroler(Lazni(IzidPogovora.Neveljavno, PogovoriService.SvojProstor));
            var nazajNaProstor = (RedirectToActionResult)await svoj.Zacni(2, S("Živijo"));
            Assert.AreEqual("Prostori", nazajNaProstor.ControllerName);
            Assert.AreEqual(PogovoriService.SvojProstor, svoj.TempData[RezervacijeController.KljucNapake]);
        }

        [TestMethod]
        public async Task Test_Api()
        {
            var service = new LazniPogovori();
            Assert.AreSame(LazniPogovori.Seznam, ((OkObjectResult)(await Api(service).Moji()).Result!).Value);
            Assert.AreEqual(new NeprebranaSporocila(3), ((OkObjectResult)(await Api(service).Neprebrana()).Result!).Value);
            Assert.AreSame(LazniPogovori.Podrobno, ((OkObjectResult)(await Api(service).Podrobnosti(7)).Result!).Value);

            var nov = (CreatedResult)(await Api(service).Zacni(new ZacetekPogovora())).Result!;
            Assert.AreEqual("/api/pogovori/7", nov.Location);
            Assert.AreSame(LazniPogovori.Podrobno, nov.Value);
            var obstojec = new LazniPogovori { Rezultat = new RezultatPogovora(IzidPogovora.Uspeh, Pogovor: LazniPogovori.Podrobno) };
            Assert.AreSame(LazniPogovori.Podrobno, ((OkObjectResult)(await Api(obstojec).Zacni(new ZacetekPogovora())).Result!).Value);

            var poslano = (CreatedResult)(await Api(service).Poslji(7, S("Živijo"))).Result!;
            Assert.AreEqual("/api/pogovori/7", poslano.Location);
            Assert.AreSame(LazniPogovori.Sporocilo, poslano.Value);

            var tuj = (ObjectResult)(await Api(Lazni(IzidPogovora.Prepovedano, PogovoriService.TujPogovor)).Podrobnosti(7)).Result!;
            Assert.AreEqual(403, tuj.StatusCode);
            Assert.AreEqual(PogovoriService.TujPogovor, ((ProblemDetails)tuj.Value!).Title);
            Assert.AreEqual(404, ((ObjectResult)(await Api(Lazni(IzidPogovora.NiNajden)).Poslji(7, S("x"))).Result!).StatusCode);
            Assert.AreEqual(400, ((ObjectResult)(await Api(Lazni(IzidPogovora.Neveljavno)).Zacni(new ZacetekPogovora())).Result!).StatusCode);
        }
    }
}
