using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Test.Controllers.Api;
using Test.Data;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Testi izračuna skupne cene (US-30).
    [TestClass]
    public sealed class CenaTests
    {
        // Ponedeljek, 14. 12. 2026 ob 10:30.
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 30, 0);
        private static readonly DateTime JutriOb18 = new(2026, 12, 15, 18, 0, 0);

        private static RezervacijaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        // ---------- Cenik ----------

        [TestMethod]
        public void Test_Cenik_UreKratCenaNaUro()
        {
            var izracun = Cenik.Izracunaj(new SportniProstor { CenaNaUro = 80m }, JutriOb18, 2);

            Assert.AreEqual(80m, izracun.CenaNaUro);
            Assert.AreEqual(2, izracun.Ure);
            Assert.AreEqual(160m, izracun.Skupaj);
            CollectionAssert.AreEqual(
                new[] { new PostavkaCene(JutriOb18, JutriOb18.AddHours(1), 80m), new PostavkaCene(JutriOb18.AddHours(1), JutriOb18.AddHours(2), 80m) },
                izracun.Postavke.ToList());
        }

        [TestMethod]
        public void Test_Cenik_NeceleCeneInBrezUr()
        {
            Assert.AreEqual(55.5m, Cenik.Izracunaj(new SportniProstor { CenaNaUro = 18.5m }, JutriOb18, 3).Skupaj);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Cenik.Izracunaj(new SportniProstor(), JutriOb18, 0));
        }

        // ---------- Cena ob oddaji ostane enaka ----------

        [TestMethod]
        public async Task Test_UstvariAsync_ShraniCeno_KiSeNeSpremeniZDrugimCenikom()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana", cena: 20m);
            prostor.UpravljalecId = "marko";
            baza.Kontekst.SaveChanges();

            var rezultat = await Service(baza).UstvariAsync(prostor.Id, JutriOb18, "ana", trajanjeUr: 2);
            Assert.AreEqual(40m, rezultat.Rezervacija!.Cena);

            // Upravljalec kasneje podraži prostor – rezervacija obdrži ceno ob oddaji.
            prostor.CenaNaUro = 35m;
            baza.Kontekst.SaveChanges();
            baza.Kontekst.ChangeTracker.Clear();

            Assert.AreEqual(40m, baza.Kontekst.Rezervacije.Single().Cena);
            var zaUpravljalca = await new UpravljanjeRezervacijService(baza.Kontekst, new FiksniCas(Zdaj))
                .PrihajajoceAsync(new Izvajalec("marko", false), samoCakajoce: true);
            Assert.AreEqual(40m, zaUpravljalca.Single().Cena);
            Assert.AreEqual(40m, (await Service(baza).PridobiMojeRezervacijeAsync("ana")).Prihajajoce.Single().Cena);
        }

        // ---------- Izračun pred rezervacijo ----------

        [TestMethod]
        public async Task Test_IzracunajCenoAsync_VeljavenTermin()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana", cena: 25m);

            var rezultat = await Service(baza).IzracunajCenoAsync(prostor.Id, JutriOb18, 2);

            Assert.AreEqual("Dvorana", rezultat.Prostor?.Naziv);
            Assert.AreEqual(50m, rezultat.Izracun?.Skupaj);
            Assert.IsNull(rezultat.Napaka);
        }

        [TestMethod]
        public async Task Test_IzracunajCenoAsync_NeobstojecProstorInNeveljavenTermin()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var neaktiven = baza.Dodaj("Zaprta", aktiven: false);

            var neobstojec = await Service(baza).IzracunajCenoAsync(999, JutriOb18, 1);
            Assert.AreEqual(new RezultatIzracunaCene(null, null, RezervacijaService.NeobstojecProstor), neobstojec);
            Assert.AreEqual(RezervacijaService.NeobstojecProstor, (await Service(baza).IzracunajCenoAsync(neaktiven.Id, JutriOb18, 1)).Napaka);

            var predolgo = await Service(baza).IzracunajCenoAsync(prostor.Id, JutriOb18, 5);
            Assert.IsNull(predolgo.Izracun);
            StringAssert.StartsWith(predolgo.Napaka, "Najdaljše dovoljeno trajanje");

            var preteklo = await Service(baza).IzracunajCenoAsync(prostor.Id, Zdaj.Date.AddHours(9), 1);
            Assert.IsNull(preteklo.Izracun);
            Assert.IsNotNull(preteklo.Napaka);
        }

        [TestMethod]
        public async Task Test_DemoPodatki_RezervacijeImajoCeno()
        {
            using var baza = new TestnaBaza();
            ZacetniPodatki.Napolni(baza.Kontekst);

            await DemoPodatki.NapolniAsync(baza.Kontekst, TestnaIdentiteta.UserManager(baza), TestnaIdentiteta.RoleManager(baza), new FiksniCas(Zdaj));

            Assert.IsTrue(baza.Kontekst.Rezervacije.ToList().All(r => r.Cena > 0));
        }

        // ---------- REST API: GET /api/rezervacije/cena ----------

        private sealed class LazniIzracun : IRezervacijaService
        {
            public RezultatIzracunaCene Rezultat { get; set; } = new(null, null, RezervacijaService.NeobstojecProstor);
            public (int ProstorId, DateTime Zacetek, int Ure)? Prejeto { get; private set; }

            public Task<RezultatIzracunaCene> IzracunajCenoAsync(int prostorId, DateTime zacetek, int trajanjeUr)
            {
                Prejeto = (prostorId, zacetek, trajanjeUr);
                return Task.FromResult(Rezultat);
            }

            public Task<KoledarViewModel?> PridobiKoledarAsync(int prostorId, DateOnly zacetniDan, int steviloDni = 7) => throw new NotSupportedException();
            public Task<NovaRezervacijaViewModel?> PripraviRezervacijoAsync(int prostorId, DateTime zacetek) => throw new NotSupportedException();
            public Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId, int trajanjeUr = 1) => throw new NotSupportedException();
            public Task<Rezervacija?> PridobiAsync(int id) => throw new NotSupportedException();
            public Task<MojeRezervacijeViewModel> PridobiMojeRezervacijeAsync(string uporabnikId) => throw new NotSupportedException();
            public Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId) => throw new NotSupportedException();
        }

        private static RezervacijeApiController Api(LazniIzracun izracun) =>
            new(izracun, null!) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };

        private static NovaRezervacijaZahteva Zahteva => new() { ProstorId = 2, Zacetek = JutriOb18, TrajanjeUr = 2 };

        [TestMethod]
        public async Task Test_Api_Cena_VrneIzracun()
        {
            var lent = new SportniProstor { Id = 2, Naziv = "Športna dvorana Lent", CenaNaUro = 80m };
            var izracun = new LazniIzracun { Rezultat = new(lent, Cenik.Izracunaj(lent, JutriOb18, 2), null) };

            var dto = ((await Api(izracun).Cena(Zahteva)).Result as OkObjectResult)?.Value as IzracunCeneDto;

            Assert.AreEqual((2, "Športna dvorana Lent", 80m, 2, 160m), (dto?.ProstorId, dto?.Prostor, dto?.CenaNaUro, dto?.Ure, dto?.Skupaj));
            Assert.HasCount(2, dto!.Postavke);
            Assert.AreEqual((2, JutriOb18, 2), izracun.Prejeto);
        }

        [TestMethod]
        [DataRow(RezervacijaService.NeobstojecProstor, StatusCodes.Status404NotFound)]
        [DataRow("Izbrani datum je v preteklosti.", StatusCodes.Status400BadRequest)]
        public async Task Test_Api_Cena_Napake(string napaka, int status)
        {
            var izracun = new LazniIzracun { Rezultat = new(null, null, napaka) };

            var odgovor = (await Api(izracun).Cena(Zahteva)).Result as ObjectResult;

            Assert.AreEqual(status, odgovor?.StatusCode);
            Assert.AreEqual(napaka, (odgovor?.Value as ProblemDetails)?.Title);
        }
    }
}
