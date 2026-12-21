using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Sistemski dnevnik in revizijska sled (US-41).
    [TestClass]
    public sealed class DnevnikTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 10, 30, 0);

        private static DnevnikService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static HttpContext Zahtevek(string metoda, string? pot, int status, ClaimsPrincipal uporabnik, string? kontroler = null, string? akcija = null)
        {
            var kontekst = new DefaultHttpContext { User = uporabnik };
            kontekst.Request.Method = metoda;
            if (pot is not null)
            {
                kontekst.Request.Path = pot;
            }

            if (kontroler is not null)
            {
                kontekst.Request.RouteValues["controller"] = kontroler;
                kontekst.Request.RouteValues["action"] = akcija;
            }

            kontekst.Response.StatusCode = status;
            return kontekst;
        }

        private static ClaimsPrincipal Ana() => new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "ana"), new Claim(ClaimTypes.Name, "ana@demo.si")], "Test"));

        // ---------- Zapisovanje ----------

        [TestMethod]
        public async Task Test_Zapisi()
        {
            using var baza = new TestnaBaza();
            var service = Service(baza);

            await service.ZapisiAsync(Zahtevek("POST", "/api/rezervacije", 201, Ana(), "RezervacijeApi", "Ustvari"));
            await service.ZapisiAsync(Zahtevek("POST", "/api/racun/prijava", 401, new ClaimsPrincipal(new ClaimsIdentity())));
            await service.ZapisiAsync(Zahtevek("DELETE", null, 204, new ClaimsPrincipal()));
            await service.ZapisiAsync(Zahtevek("PUT", "/" + new string('x', 400), 200, Ana()));

            var zapisi = await baza.Kontekst.Dnevnik.AsNoTracking().OrderBy(z => z.Id).ToListAsync();
            Assert.HasCount(4, zapisi);
            var prvi = zapisi[0];
            Assert.AreEqual(Zdaj, prvi.Cas);
            Assert.AreEqual("ana", prvi.UporabnikId);
            Assert.AreEqual("ana@demo.si", prvi.Uporabnik);
            Assert.AreEqual("POST", prvi.Metoda);
            Assert.AreEqual("/api/rezervacije", prvi.Pot);
            Assert.AreEqual("RezervacijeApi/Ustvari", prvi.Akcija);
            Assert.AreEqual(201, prvi.Status);

            Assert.IsNull(zapisi[1].UporabnikId);
            Assert.AreEqual(DnevnikService.Neprijavljen, zapisi[1].Uporabnik);
            Assert.AreEqual(401, zapisi[1].Status);
            Assert.AreEqual(DnevnikService.Neprijavljen, zapisi[2].Uporabnik);
            Assert.AreEqual("/", zapisi[2].Pot);
            Assert.AreEqual("/", zapisi[2].Akcija);
            Assert.AreEqual(300, zapisi[3].Pot.Length);
        }

        [TestMethod]
        public async Task Test_Middleware_ZapisujeSamoSpremembe()
        {
            var zapisani = new List<string>();
            var dnevnik = new LazenDnevnik(zapisani);
            var poklican = 0;
            var middleware = new RevizijskaSledMiddleware(_ =>
            {
                poklican++;
                return Task.CompletedTask;
            });

            foreach (var metoda in new[] { "GET", "POST", "put", "PATCH", "delete", "HEAD" })
            {
                await middleware.InvokeAsync(Zahtevek(metoda, "/x", 200, Ana()), dnevnik);
            }

            Assert.AreEqual(6, poklican);
            CollectionAssert.AreEqual(new[] { "POST", "put", "PATCH", "delete" }, zapisani);
        }

        private sealed class LazenDnevnik(List<string> zapisani) : IDnevnikService
        {
            public StranDnevnika Stran { get; } = new([], 0, 1, 1);
            public DnevnikFilter? Filter { get; private set; }

            public Task ZapisiAsync(HttpContext kontekst)
            {
                zapisani.Add(kontekst.Request.Method);
                return Task.CompletedTask;
            }

            public Task<StranDnevnika> PregledAsync(DnevnikFilter filter)
            {
                Filter = filter;
                return Task.FromResult(Stran);
            }
        }

        // ---------- Pregled ----------

        private static void Napolni(TestnaBaza baza)
        {
            for (var i = 1; i <= 60; i++)
            {
                baza.Kontekst.Dnevnik.Add(new ZapisDnevnika
                {
                    Cas = new DateTime(2026, 12, 1, 8, 0, 0).AddHours(i * 6),
                    UporabnikId = i % 2 == 0 ? "ana" : "marko",
                    Uporabnik = i % 2 == 0 ? "ana@demo.si" : "Upravljalec@Demo.si",
                    Metoda = "POST",
                    Pot = i % 3 == 0 ? "/api/rezervacije" : "/Prostori/Uredi/1",
                    Akcija = i % 3 == 0 ? "RezervacijeApi/Ustvari" : "UpravljanjeProstorov/Uredi",
                    Status = i % 10 == 0 ? 409 : 200
                });
            }

            baza.Kontekst.SaveChanges();
        }

        [TestMethod]
        public async Task Test_Pregled_StraniInVrstniRed()
        {
            using var baza = new TestnaBaza();
            Napolni(baza);
            var service = Service(baza);

            var prva = await service.PregledAsync(new DnevnikFilter());
            Assert.AreEqual(60, prva.Skupaj);
            Assert.AreEqual(2, prva.Strani);
            Assert.HasCount(50, prva.Zapisi);
            Assert.AreEqual(60, prva.Zapisi[0].Id);
            Assert.IsTrue(prva.Zapisi.Zip(prva.Zapisi.Skip(1)).All(p => p.First.Cas >= p.Second.Cas));

            var druga = await service.PregledAsync(new DnevnikFilter { Stran = 2 });
            Assert.HasCount(10, druga.Zapisi);
            Assert.AreEqual(1, druga.Zapisi[^1].Id);

            var predaleč = await service.PregledAsync(new DnevnikFilter { Stran = 9 });
            Assert.AreEqual(2, predaleč.Stran);

            var prazen = await Service(new TestnaBaza()).PregledAsync(new DnevnikFilter { Stran = 3 });
            Assert.AreEqual(new StranDnevnika([], 0, 1, 1) with { Zapisi = prazen.Zapisi }, prazen);
            Assert.IsEmpty(prazen.Zapisi);

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PregledAsync(null!));
        }

        [TestMethod]
        public async Task Test_Pregled_Filtri()
        {
            using var baza = new TestnaBaza();
            Napolni(baza);
            var service = Service(baza);

            var marko = await service.PregledAsync(new DnevnikFilter { Iskanje = "  UPRAVLJALEC@demo " });
            Assert.AreEqual(30, marko.Skupaj);
            Assert.IsTrue(marko.Zapisi.All(z => z.UporabnikId == "marko"));

            Assert.AreEqual(20, (await service.PregledAsync(new DnevnikFilter { Iskanje = "rezervacijeapi" })).Skupaj);
            Assert.AreEqual(40, (await service.PregledAsync(new DnevnikFilter { Iskanje = "/prostori/" })).Skupaj);
            Assert.AreEqual(60, (await service.PregledAsync(new DnevnikFilter { Iskanje = "   " })).Skupaj);

            var neuspesni = await service.PregledAsync(new DnevnikFilter { SamoNeuspesni = true });
            Assert.AreEqual(6, neuspesni.Skupaj);
            Assert.IsTrue(neuspesni.Zapisi.All(z => !z.Uspesno && z.Status == 409));

            // 1. 12. ob 8:00 + i * 6 h: 3. 12. zajema zapise 7–10.
            var dan = await service.PregledAsync(new DnevnikFilter { Od = new DateOnly(2026, 12, 3), Do = new DateOnly(2026, 12, 3) });
            CollectionAssert.AreEqual(new[] { 10, 9, 8, 7 }, dan.Zapisi.Select(z => z.Id).ToArray());
            Assert.AreEqual(4, dan.Skupaj);
        }

        [TestMethod]
        public void Test_Filter_Validacija()
        {
            Assert.HasCount(1, new DnevnikFilter { Od = new DateOnly(2026, 12, 2), Do = new DateOnly(2026, 12, 1) }.Validate(null!));
            Assert.IsEmpty(new DnevnikFilter { Od = new DateOnly(2026, 12, 1), Do = new DateOnly(2026, 12, 1) }.Validate(null!));
            Assert.IsEmpty(new DnevnikFilter { Od = new DateOnly(2026, 12, 1) }.Validate(null!));
        }

        // ---------- Kontrolerja ----------

        [TestMethod]
        public async Task Test_Kontrolerja()
        {
            Assert.AreEqual("Administrator", ((AuthorizeAttribute)typeof(DnevnikController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            Assert.AreEqual("Administrator", ((AuthorizeAttribute)typeof(DnevnikApiController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single()).Roles);
            var dnevnik = new LazenDnevnik([]);
            var filter = new DnevnikFilter { Iskanje = "ana" };

            var model = (DnevnikViewModel)((ViewResult)await new DnevnikController(dnevnik).Index(filter)).Model!;
            Assert.AreSame(filter, model.Filter);
            Assert.AreSame(dnevnik.Stran, model.Rezultat);
            Assert.AreSame(filter, dnevnik.Filter);

            var neveljaven = new DnevnikController(dnevnik);
            neveljaven.ModelState.AddModelError("Do", "Napaka.");
            Assert.IsNull(((DnevnikViewModel)((ViewResult)await neveljaven.Index(new DnevnikFilter())).Model!).Rezultat);

            var ok = (OkObjectResult)(await new DnevnikApiController(dnevnik).Pregled(filter)).Result!;
            Assert.AreSame(dnevnik.Stran, ok.Value);
        }
    }
}
