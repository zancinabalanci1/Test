using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    /// <summary>
    /// Filter po razpoložljivosti (US-07) in razpoložljivost v podrobnostih prostora (US-08).
    /// </summary>
    [TestClass]
    public sealed class ProstorRazpolozljivostTests
    {
        // Ponedeljek, 14. 12. 2026 ob 10:30.
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 30, 0);
        private static readonly DateOnly Danes = DateOnly.FromDateTime(Zdaj);
        private static readonly DateOnly Jutri = Danes.AddDays(1);

        private static ProstorService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, string naziv, int od = 8, int doo = 22)
        {
            var prostor = baza.Dodaj(naziv);
            prostor.DelovniCasOd = new TimeOnly(od, 0);
            prostor.DelovniCasDo = new TimeOnly(doo, 0);
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static void Rezerviraj(TestnaBaza baza, SportniProstor prostor, DateOnly dan, int od, int doo,
            StatusRezervacije status = StatusRezervacije.Potrjena)
        {
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = "ana",
                Zacetek = dan.ToDateTime(new TimeOnly(od, 0)),
                Konec = dan.ToDateTime(new TimeOnly(doo, 0)),
                Status = status
            });
            baza.Kontekst.SaveChanges();
        }

        private static async Task<List<string>> Najdeni(TestnaBaza baza, DateOnly? dan, int? ura) =>
            (await Service(baza).IsciAsync(new IskanjeProstorov { ProstDne = dan, ProstOb = ura }))
                .Select(p => p.Naziv).ToList();

        // ---------- Filter po razpoložljivosti (US-07) ----------

        [TestMethod]
        public async Task Test_ProstNaDanInUro_IzpustiZasedeneInZaprte()
        {
            using var baza = new TestnaBaza();
            Prostor(baza, "Alfa");
            var beta = Prostor(baza, "Beta");
            Prostor(baza, "Gama", od: 16);
            Rezerviraj(baza, beta, Jutri, 8, 10, StatusRezervacije.NeObdelana);

            CollectionAssert.AreEqual(new[] { "Alfa" }, await Najdeni(baza, Jutri, 9));
            CollectionAssert.AreEqual(new[] { "Alfa", "Beta", "Gama" }, await Najdeni(baza, Jutri, 18));
        }

        [TestMethod]
        public async Task Test_ProstNaDan_VesDanZasedenProstorIzpade()
        {
            using var baza = new TestnaBaza();
            Prostor(baza, "Alfa");
            var beta = Prostor(baza, "Beta");
            var gama = Prostor(baza, "Gama");
            Rezerviraj(baza, beta, Jutri, 8, 22);
            Rezerviraj(baza, gama, Jutri, 8, 22, StatusRezervacije.Preklicana);
            Rezerviraj(baza, gama, Jutri.AddDays(1), 8, 22);

            CollectionAssert.AreEqual(new[] { "Alfa", "Gama" }, await Najdeni(baza, Jutri, null));
        }

        [TestMethod]
        public async Task Test_SamoUra_VeljaZaDanesInIzpustiPretekle()
        {
            using var baza = new TestnaBaza();
            Prostor(baza, "Alfa");
            var beta = Prostor(baza, "Beta");
            Rezerviraj(baza, beta, Danes, 12, 13);

            Assert.HasCount(0, await Najdeni(baza, null, 10));
            CollectionAssert.AreEqual(new[] { "Alfa", "Beta" }, await Najdeni(baza, null, 11));
            CollectionAssert.AreEqual(new[] { "Alfa" }, await Najdeni(baza, null, 12));
        }

        [TestMethod]
        public async Task Test_PreteklDan_NiProstihTerminov()
        {
            using var baza = new TestnaBaza();
            Prostor(baza, "Alfa");

            Assert.HasCount(0, await Najdeni(baza, Danes.AddDays(-1), null));
        }

        [TestMethod]
        public async Task Test_RazpolozljivostSKombinacijoFiltrov()
        {
            using var baza = new TestnaBaza();
            Prostor(baza, "Alfa");
            var bazen = baza.Dodaj("Bazen Pristan", tip: TipProstora.Bazen);

            var najdeni = await Service(baza).IsciAsync(new IskanjeProstorov { Tip = TipProstora.Bazen, ProstDne = Jutri, ProstOb = 10 });

            Assert.AreEqual(bazen.Id, najdeni.Single().Id);
        }

        [TestMethod]
        public void Test_ImaPogoje_Razpolozljivost()
        {
            Assert.IsFalse(new IskanjeProstorov().ImaPogoje);
            Assert.IsTrue(new IskanjeProstorov { ProstDne = Jutri }.ImaPogoje);
            Assert.IsTrue(new IskanjeProstorov { ProstOb = 18 }.ImaPogoje);
        }

        // ---------- Razpoložljivost v podrobnostih (US-08) ----------

        [TestMethod]
        public async Task Test_Razpolozljivost_ProstiDanesInPrviTermin()
        {
            using var baza = new TestnaBaza();
            var alfa = Prostor(baza, "Alfa");
            Rezerviraj(baza, alfa, Danes, 11, 12);

            // Danes ostanejo ure od 12:00 do 21:00 (ura 11 je zasedena, 10 se je že začela).
            Assert.AreEqual(new RazpolozljivostProstora(10, Danes.ToDateTime(new TimeOnly(12, 0))),
                await Service(baza).PridobiRazpolozljivostAsync(alfa));
        }

        [TestMethod]
        public async Task Test_Razpolozljivost_DanesNicPrviTerminJutri()
        {
            using var baza = new TestnaBaza();
            var jutranji = Prostor(baza, "Jutranji", od: 8, doo: 10);

            Assert.AreEqual(new RazpolozljivostProstora(0, Jutri.ToDateTime(new TimeOnly(8, 0))),
                await Service(baza).PridobiRazpolozljivostAsync(jutranji));
        }

        [TestMethod]
        public async Task Test_Razpolozljivost_NiTerminov()
        {
            using var baza = new TestnaBaza();
            var zaprt = Prostor(baza, "Zaprt", od: 10, doo: 10);

            Assert.AreEqual(new RazpolozljivostProstora(0, null), await Service(baza).PridobiRazpolozljivostAsync(zaprt));
        }
    }
}
