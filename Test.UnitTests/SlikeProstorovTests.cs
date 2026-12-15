using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    /// <summary>
    /// Nadomestek servisa za fotografije za teste kontrolerjev.
    /// </summary>
    internal sealed class LazneSlike : ISlikeProstorovService
    {
        public RezultatSlike Rezultat { get; set; } = new(IzidSlike.Uspeh, "Fotografija je dodana.", 5);
        public SlikeZaUpravljalca ZaUpravljalca { get; set; } =
            new(IzidSlike.Uspeh, new SportniProstor { Id = 5, Naziv = "Lent" }, [11, 12]);
        public SlikaProstora? Slika { get; set; }
        public (int ProstorId, string Ime, byte[] Vsebina, Izvajalec Kdo)? PrejetoDodajanje { get; private set; }
        public (int SlikaId, Izvajalec Kdo)? PrejetoBrisanje { get; private set; }
        public IReadOnlyCollection<int>? PrejetiProstori { get; private set; }

        public Task<IReadOnlyList<int>> IdjiAsync(int prostorId) => Task.FromResult<IReadOnlyList<int>>([11, 12]);

        public Task<IReadOnlyDictionary<int, int>> NaslovneAsync(IReadOnlyCollection<int> prostorIdji)
        {
            PrejetiProstori = prostorIdji;
            return Task.FromResult<IReadOnlyDictionary<int, int>>(prostorIdji.ToDictionary(id => id, id => id * 10));
        }

        public Task<SlikaProstora?> PridobiAsync(int id) => Task.FromResult(Slika);

        public Task<SlikeZaUpravljalca> ZaUpravljalcaAsync(int prostorId, Izvajalec kdo) => Task.FromResult(ZaUpravljalca);

        public Task<RezultatSlike> DodajAsync(int prostorId, string imeDatoteke, byte[] vsebina, Izvajalec kdo)
        {
            PrejetoDodajanje = (prostorId, imeDatoteke, vsebina, kdo);
            return Task.FromResult(Rezultat);
        }

        public Task<RezultatSlike> IzbrisiAsync(int slikaId, Izvajalec kdo)
        {
            PrejetoBrisanje = (slikaId, kdo);
            return Task.FromResult(Rezultat);
        }
    }

    /// <summary>
    /// Fotografije športnih prostorov (US-08): servis, upravljanje in prikaz.
    /// </summary>
    [TestClass]
    public sealed class SlikeProstorovTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
        private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
        private static readonly byte[] Gif = "GIF89a"u8.ToArray();
        private static readonly byte[] Webp = "RIFF\0\0\0\0WEBPVP8 "u8.ToArray();

        private static SlikeProstorovService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, string naziv = "Lent", string upravljalec = "marko", bool aktiven = true)
        {
            var prostor = baza.Dodaj(naziv, aktiven: aktiven);
            prostor.UpravljalecId = upravljalec;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        // ---------- Zaznavanje vrste ----------

        [TestMethod]
        public void Test_ZaznajVrsto()
        {
            Assert.AreEqual("image/jpeg", SlikeProstorovService.ZaznajVrsto(Jpeg));
            Assert.AreEqual("image/png", SlikeProstorovService.ZaznajVrsto(Png));
            Assert.AreEqual("image/gif", SlikeProstorovService.ZaznajVrsto(Gif));
            Assert.AreEqual("image/webp", SlikeProstorovService.ZaznajVrsto(Webp));
            Assert.IsNull(SlikeProstorovService.ZaznajVrsto("RIFF\0\0\0\0WAVEfmt "u8.ToArray()));
            Assert.IsNull(SlikeProstorovService.ZaznajVrsto("<html><script>"u8.ToArray()));
            Assert.IsNull(SlikeProstorovService.ZaznajVrsto([0xFF]));
            Assert.IsNull(SlikeProstorovService.ZaznajVrsto([]));
        }

        // ---------- Dodajanje ----------

        [TestMethod]
        public async Task Test_DodajAsync_ShraniFotografijo()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            var rezultat = await Service(baza).DodajAsync(lent.Id, @"C:\Slike\dvorana.png", Png, Marko);

            Assert.AreEqual(new RezultatSlike(IzidSlike.Uspeh, "Fotografija je dodana.", lent.Id), rezultat);
            var slika = baza.Kontekst.SlikeProstorov.Single();
            Assert.AreEqual(("dvorana.png", "image/png", lent.Id, Zdaj), (slika.Ime, slika.VrstaVsebine, slika.SportniProstorId, slika.Dodano));
            CollectionAssert.AreEqual(Png, slika.Vsebina);
        }

        [TestMethod]
        public async Task Test_DodajAsync_ImeDatoteke()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            await Service(baza).DodajAsync(lent.Id, "  ", Jpeg, Marko);
            await Service(baza).DodajAsync(lent.Id, "mapa/" + new string('a', 250) + ".jpg", Jpeg, Admin);

            var imena = baza.Kontekst.SlikeProstorov.OrderBy(s => s.Id).Select(s => s.Ime).ToList();
            Assert.AreEqual("fotografija", imena[0]);
            Assert.AreEqual(200, imena[1].Length);
        }

        [TestMethod]
        public async Task Test_DodajAsync_NeobstojecInTujProstor()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            Assert.AreEqual(IzidSlike.NiNajdena, (await Service(baza).DodajAsync(999, "a.jpg", Jpeg, Marko)).Izid);
            Assert.AreEqual(new RezultatSlike(IzidSlike.Prepovedano, SlikeProstorovService.TujProstor, lent.Id),
                await Service(baza).DodajAsync(lent.Id, "a.jpg", Jpeg, Luka));
            Assert.AreEqual(0, baza.Kontekst.SlikeProstorov.Count());
        }

        [TestMethod]
        [DataRow(0, "Izberite fotografijo, ki jo želite dodati.")]
        [DataRow(1, "Fotografija je prevelika. Največja dovoljena velikost je 2 MB.")]
        [DataRow(2, "Dovoljene so samo fotografije v obliki JPG, PNG, GIF ali WebP.")]
        public async Task Test_DodajAsync_NeveljavnaDatoteka(int primer, string sporocilo)
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            byte[] vsebina = primer switch
            {
                0 => [],
                1 => [.. Jpeg, .. new byte[SlikeProstorovService.NajvecjaVelikost]],
                _ => "<svg onload=alert(1)>"u8.ToArray()
            };

            var rezultat = await Service(baza).DodajAsync(lent.Id, "slika.jpg", vsebina, Marko);

            Assert.AreEqual(new RezultatSlike(IzidSlike.Neveljavno, sporocilo, lent.Id), rezultat);
            Assert.AreEqual(0, baza.Kontekst.SlikeProstorov.Count());
        }

        [TestMethod]
        public async Task Test_DodajAsync_NajvecSestFotografij()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            for (var i = 0; i < SlikeProstorovService.NajvecSlik; i++)
            {
                Assert.AreEqual(IzidSlike.Uspeh, (await Service(baza).DodajAsync(lent.Id, $"{i}.jpg", Jpeg, Marko)).Izid);
            }

            var rezultat = await Service(baza).DodajAsync(lent.Id, "prevec.jpg", Jpeg, Marko);

            Assert.AreEqual(IzidSlike.Neveljavno, rezultat.Izid);
            StringAssert.StartsWith(rezultat.Sporocilo, "Prostor ima lahko največ 6 fotografij.");
            Assert.AreEqual(SlikeProstorovService.NajvecSlik, baza.Kontekst.SlikeProstorov.Count());
        }

        // ---------- Branje ----------

        [TestMethod]
        public async Task Test_IdjiNaslovneInPridobi()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            var tabor = Prostor(baza, "Tabor");
            var tezno = Prostor(baza, "Tezno");
            var service = Service(baza);
            await service.DodajAsync(lent.Id, "1.jpg", Jpeg, Marko);
            await service.DodajAsync(tabor.Id, "2.gif", Gif, Marko);
            await service.DodajAsync(lent.Id, "3.webp", Webp, Marko);
            var idji = baza.Kontekst.SlikeProstorov.OrderBy(s => s.Id).Select(s => s.Id).ToList();

            CollectionAssert.AreEqual(new[] { idji[0], idji[2] }, (await service.IdjiAsync(lent.Id)).ToList());
            Assert.HasCount(0, await service.IdjiAsync(tezno.Id));

            var naslovne = await service.NaslovneAsync([lent.Id, tabor.Id, tezno.Id]);
            Assert.HasCount(2, naslovne);
            Assert.AreEqual(idji[0], naslovne[lent.Id]);
            Assert.AreEqual(idji[1], naslovne[tabor.Id]);

            Assert.AreEqual("image/gif", (await service.PridobiAsync(idji[1]))?.VrstaVsebine);
            Assert.IsNull(await service.PridobiAsync(999));
        }

        [TestMethod]
        public async Task Test_ZaUpravljalcaAsync()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza, aktiven: false);
            await Service(baza).DodajAsync(lent.Id, "1.jpg", Jpeg, Marko);

            var moj = await Service(baza).ZaUpravljalcaAsync(lent.Id, Marko);
            Assert.AreEqual(IzidSlike.Uspeh, moj.Izid);
            Assert.AreEqual("Lent", moj.Prostor?.Naziv);
            Assert.HasCount(1, moj.Slike);

            Assert.AreEqual(IzidSlike.Uspeh, (await Service(baza).ZaUpravljalcaAsync(lent.Id, Admin)).Izid);
            Assert.AreEqual(new SlikeZaUpravljalca(IzidSlike.Prepovedano, null, []).Izid, (await Service(baza).ZaUpravljalcaAsync(lent.Id, Luka)).Izid);
            Assert.AreEqual(IzidSlike.NiNajdena, (await Service(baza).ZaUpravljalcaAsync(999, Marko)).Izid);
        }

        // ---------- Brisanje ----------

        [TestMethod]
        public async Task Test_IzbrisiAsync()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            await Service(baza).DodajAsync(lent.Id, "1.jpg", Jpeg, Marko);
            var id = baza.Kontekst.SlikeProstorov.Single().Id;

            Assert.AreEqual(new RezultatSlike(IzidSlike.Prepovedano, SlikeProstorovService.TujProstor, lent.Id),
                await Service(baza).IzbrisiAsync(id, Luka));
            Assert.AreEqual(new RezultatSlike(IzidSlike.Uspeh, "Fotografija je izbrisana.", lent.Id),
                await Service(baza).IzbrisiAsync(id, Marko));
            Assert.AreEqual(IzidSlike.NiNajdena, (await Service(baza).IzbrisiAsync(id, Marko)).Izid);
            Assert.AreEqual(0, baza.Kontekst.SlikeProstorov.Count());
        }

        [TestMethod]
        public async Task Test_IzbrisanProstor_IzbriseFotografije()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            await Service(baza).DodajAsync(lent.Id, "1.jpg", Jpeg, Marko);
            baza.Kontekst.ChangeTracker.Clear();

            baza.Kontekst.SportniProstori.Remove(baza.Kontekst.SportniProstori.Single());
            baza.Kontekst.SaveChanges();

            Assert.AreEqual(0, baza.Kontekst.SlikeProstorov.Count());
        }

        // ---------- Kontroler za upravljalca ----------

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
        };

        private static SlikeProstorovController Kontroler(LazneSlike slike)
        {
            var http = Http();
            return new SlikeProstorovController(slike)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        private static IFormFile Datoteka(byte[] vsebina, string ime = "dvorana.jpg") =>
            new FormFile(new MemoryStream(vsebina), 0, vsebina.Length, "datoteka", ime);

        [TestMethod]
        public void Test_Kontroler_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator",
                typeof(SlikeProstorovController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var slike = new LazneSlike();

            var model = (await Kontroler(slike).Index(5) as ViewResult)?.Model as SlikeProstoraViewModel;
            Assert.AreEqual("Lent", model?.Prostor.Naziv);
            CollectionAssert.AreEqual(new[] { 11, 12 }, model!.Slike.ToList());

            slike.ZaUpravljalca = new(IzidSlike.Prepovedano, null, []);
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(slike).Index(5));

            slike.ZaUpravljalca = new(IzidSlike.NiNajdena, null, []);
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(slike).Index(5));
        }

        [TestMethod]
        public async Task Test_Kontroler_Dodaj_PreberiDatoteko()
        {
            var slike = new LazneSlike();
            var controller = Kontroler(slike);

            var rezultat = await controller.Dodaj(5, Datoteka(Jpeg)) as RedirectToActionResult;

            Assert.AreEqual((nameof(SlikeProstorovController.Index), (object?)5), (rezultat?.ActionName, rezultat?.RouteValues?["id"]));
            Assert.AreEqual("Fotografija je dodana.", controller.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual((5, "dvorana.jpg", "marko"), (slike.PrejetoDodajanje?.ProstorId, slike.PrejetoDodajanje?.Ime, slike.PrejetoDodajanje?.Kdo.Id));
            CollectionAssert.AreEqual(Jpeg, slike.PrejetoDodajanje?.Vsebina);
        }

        [TestMethod]
        public async Task Test_Kontroler_Dodaj_BrezDatotekeInPrevelika()
        {
            var slike = new LazneSlike { Rezultat = new(IzidSlike.Neveljavno, "Napaka.", 5) };

            var controller = Kontroler(slike);
            await controller.Dodaj(5, null);
            Assert.AreEqual((string.Empty, 0), (slike.PrejetoDodajanje?.Ime, slike.PrejetoDodajanje?.Vsebina.Length));
            Assert.AreEqual("Napaka.", controller.TempData[UporabnikiController.KljucNapake]);

            await Kontroler(slike).Dodaj(5, Datoteka(new byte[SlikeProstorovService.NajvecjaVelikost + 10]));
            Assert.AreEqual(SlikeProstorovService.NajvecjaVelikost + 1, slike.PrejetoDodajanje?.Vsebina.Length);
        }

        [TestMethod]
        public async Task Test_Kontroler_Izbrisi()
        {
            var slike = new LazneSlike { Rezultat = new(IzidSlike.Uspeh, "Fotografija je izbrisana.", 5) };

            Assert.IsInstanceOfType<RedirectToActionResult>(await Kontroler(slike).Izbrisi(11));
            Assert.AreEqual(11, slike.PrejetoBrisanje?.SlikaId);

            slike.Rezultat = new(IzidSlike.NiNajdena, "Ne obstaja.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(slike).Izbrisi(11));

            slike.Rezultat = new(IzidSlike.Prepovedano, "Tuj.", 5);
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(slike).Izbrisi(11));
        }

        // ---------- Prikaz fotografije ----------

        [TestMethod]
        public async Task Test_Prikaz_Slika()
        {
            var slike = new LazneSlike { Slika = new SlikaProstora { Id = 11, VrstaVsebine = "image/png", Vsebina = Png } };
            var controller = new ProstoriController(new NeuporabljeniProstori(), slike)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };

            var datoteka = await controller.Slika(11) as FileContentResult;

            Assert.AreEqual("image/png", datoteka?.ContentType);
            CollectionAssert.AreEqual(Png, datoteka?.FileContents);
            Assert.AreEqual("nosniff", controller.Response.Headers.XContentTypeOptions.ToString());

            slike.Slika = null;
            Assert.IsInstanceOfType<NotFoundResult>(await controller.Slika(99));
        }

        [TestMethod]
        public async Task Test_Seznam_NaslovneSlike()
        {
            var slike = new LazneSlike();
            var prostori = new NeuporabljeniProstori();
            var controller = new ProstoriController(prostori, slike);

            var model = (await controller.Index(new IskanjeProstorov()) as ViewResult)?.Model as ProstoriIndexViewModel;

            CollectionAssert.AreEqual(new[] { 3, 4 }, slike.PrejetiProstori!.ToList());
            Assert.AreEqual(30, model?.NaslovneSlike[3]);
        }

        private sealed class NeuporabljeniProstori : IProstorService
        {
            public Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje) =>
                Task.FromResult<IReadOnlyList<SportniProstor>>([new SportniProstor { Id = 3 }, new SportniProstor { Id = 4 }]);

            public Task<SportniProstor?> PridobiAsync(int id) => throw new NotSupportedException();

            public Task<IReadOnlyList<string>> PridobiMestaAsync() => Task.FromResult<IReadOnlyList<string>>([]);

            public Task<RazpolozljivostProstora> PridobiRazpolozljivostAsync(SportniProstor prostor) =>
                throw new NotSupportedException();
        }
    }
}
