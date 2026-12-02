using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class ProstorServiceTests
    {
        private static List<string> Nazivi(IEnumerable<SportniProstor> prostori) =>
            prostori.Select(p => p.Naziv).ToList();

        // ---------- IsciAsync: brez pogojev ----------

        [TestMethod]
        public async Task Test_IsciAsync_BrezPogojev_VrneVseAktivneProstore()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa");
            baza.Dodaj("Beta");
            baza.Dodaj("Zaprt", aktiven: false);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov());

            CollectionAssert.AreEqual(new List<string> { "Alfa", "Beta" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_NullPogoji_VrzeIzjemo()
        {
            using var baza = new TestnaBaza();
            var service = new ProstorService(baza.Kontekst);

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.IsciAsync(null!));
        }

        // ---------- IsciAsync: iskanje po nazivu in lokaciji (US-06) ----------

        [TestMethod]
        public async Task Test_IsciAsync_PoNazivu_NeobcutljivoNaVelikeCrke()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Telovadnica Tabor");
            baza.Dodaj("Bazen Center");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Iskanje = "  tabor " });

            CollectionAssert.AreEqual(new List<string> { "Telovadnica Tabor" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_PoNazivu_DelujeSSumniki()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Športna dvorana Šoštanj", mesto: "Šoštanj");
            baza.Dodaj("Telovadnica Tabor");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Iskanje = "ŠPORTNA" });

            CollectionAssert.AreEqual(new List<string> { "Športna dvorana Šoštanj" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_PoNaslovu_NajdeProstor()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", naslov: "Koroška cesta 5");
            baza.Dodaj("Beta", naslov: "Ptujska cesta 1");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Iskanje = "koroška" });

            CollectionAssert.AreEqual(new List<string> { "Alfa" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_PoMestuVBesedilu_NajdeProstor()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", mesto: "Celje");
            baza.Dodaj("Beta", mesto: "Maribor");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Iskanje = "celje" });

            CollectionAssert.AreEqual(new List<string> { "Alfa" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_BesediloBrezZadetkov_VrnePrazenSeznam()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Iskanje = "neobstojece" });

            Assert.AreEqual(0, rezultat.Count);
        }

        // ---------- IsciAsync: filtriranje (US-07) ----------

        [TestMethod]
        public async Task Test_IsciAsync_FilterMesto_VrneSamoProstoreIzMesta()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", mesto: "Ljubljana");
            baza.Dodaj("Beta", mesto: "Maribor");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Mesto = " Ljubljana " });

            CollectionAssert.AreEqual(new List<string> { "Alfa" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_FilterTip_VrneSamoIzbranoVrsto()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", tip: TipProstora.Bazen);
            baza.Dodaj("Beta", tip: TipProstora.Fitnes);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Tip = TipProstora.Fitnes });

            CollectionAssert.AreEqual(new List<string> { "Beta" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_FilterMaxCena_VkljucujeMejo()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", cena: 20m);
            baza.Dodaj("Beta", cena: 30m);
            baza.Dodaj("Gama", cena: 30.5m);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { MaxCena = 30m });

            CollectionAssert.AreEqual(new List<string> { "Alfa", "Beta" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_NegativnaMaxCena_SeIgnorira()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", cena: 20m);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { MaxCena = -5m });

            Assert.AreEqual(1, rezultat.Count);
        }

        [TestMethod]
        public async Task Test_IsciAsync_FilterMinKapaciteta_VkljucujeMejo()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", kapaciteta: 10);
            baza.Dodaj("Beta", kapaciteta: 50);
            baza.Dodaj("Gama", kapaciteta: 49);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { MinKapaciteta = 50 });

            CollectionAssert.AreEqual(new List<string> { "Beta" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_MinKapacitetaNic_SeIgnorira()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa", kapaciteta: 10);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { MinKapaciteta = 0 });

            Assert.AreEqual(1, rezultat.Count);
        }

        [TestMethod]
        public async Task Test_IsciAsync_KombinacijaFiltrov_VrneSamoUstrezne()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Prava", mesto: "Maribor", tip: TipProstora.Telovadnica, cena: 30m, kapaciteta: 40);
            baza.Dodaj("Predraga", mesto: "Maribor", tip: TipProstora.Telovadnica, cena: 90m, kapaciteta: 40);
            baza.Dodaj("Premajhna", mesto: "Maribor", tip: TipProstora.Telovadnica, cena: 30m, kapaciteta: 5);
            baza.Dodaj("Drugo mesto", mesto: "Celje", tip: TipProstora.Telovadnica, cena: 30m, kapaciteta: 40);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov
            {
                Iskanje = "pra",
                Mesto = "Maribor",
                Tip = TipProstora.Telovadnica,
                MaxCena = 50m,
                MinKapaciteta = 20
            });

            CollectionAssert.AreEqual(new List<string> { "Prava" }, Nazivi(rezultat));
        }

        // ---------- IsciAsync: razvrščanje ----------

        [TestMethod]
        public async Task Test_IsciAsync_RazvrstiPoNazivu_AbecedniVrstniRed()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Cvet");
            baza.Dodaj("alfa");
            baza.Dodaj("Beta");
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Razvrsti = RazvrstiPo.Naziv });

            CollectionAssert.AreEqual(new List<string> { "alfa", "Beta", "Cvet" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_RazvrstiPoCeniNarascajoce_NajprejNajcenejsi()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Draga", cena: 50m);
            baza.Dodaj("Poceni", cena: 10m);
            baza.Dodaj("Srednja", cena: 25m);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Razvrsti = RazvrstiPo.CenaNarascajoce });

            CollectionAssert.AreEqual(new List<string> { "Poceni", "Srednja", "Draga" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_RazvrstiPoCeniPadajoce_NajprejNajdrazji()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Draga", cena: 50m);
            baza.Dodaj("Poceni", cena: 10m);
            baza.Dodaj("Srednja", cena: 25m);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Razvrsti = RazvrstiPo.CenaPadajoce });

            CollectionAssert.AreEqual(new List<string> { "Draga", "Srednja", "Poceni" }, Nazivi(rezultat));
        }

        [TestMethod]
        public async Task Test_IsciAsync_RazvrstiPoKapaciteti_NajprejNajvecji()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Mala", kapaciteta: 5);
            baza.Dodaj("Velika", kapaciteta: 300);
            baza.Dodaj("Srednja", kapaciteta: 40);
            var service = new ProstorService(baza.Kontekst);

            var rezultat = await service.IsciAsync(new IskanjeProstorov { Razvrsti = RazvrstiPo.Kapaciteta });

            CollectionAssert.AreEqual(new List<string> { "Velika", "Srednja", "Mala" }, Nazivi(rezultat));
        }

        // ---------- PridobiAsync (US-08) ----------

        [TestMethod]
        public async Task Test_PridobiAsync_ObstojecProstor_VrneProstor()
        {
            using var baza = new TestnaBaza();
            var dodan = baza.Dodaj("Alfa", mesto: "Celje", cena: 15m);
            var service = new ProstorService(baza.Kontekst);

            var prostor = await service.PridobiAsync(dodan.Id);

            Assert.IsNotNull(prostor);
            Assert.AreEqual("Alfa", prostor.Naziv);
            Assert.AreEqual("Celje", prostor.Mesto);
            Assert.AreEqual(15m, prostor.CenaNaUro);
        }

        [TestMethod]
        public async Task Test_PridobiAsync_NeobstojecId_VrneNull()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Alfa");
            var service = new ProstorService(baza.Kontekst);

            var prostor = await service.PridobiAsync(9999);

            Assert.IsNull(prostor);
        }

        [TestMethod]
        public async Task Test_PridobiAsync_NeaktivenProstor_VrneNull()
        {
            using var baza = new TestnaBaza();
            var dodan = baza.Dodaj("Zaprt", aktiven: false);
            var service = new ProstorService(baza.Kontekst);

            var prostor = await service.PridobiAsync(dodan.Id);

            Assert.IsNull(prostor);
        }

        // ---------- PridobiMestaAsync ----------

        [TestMethod]
        public async Task Test_PridobiMestaAsync_VrneUnikatnaMestaPoAbecedi()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("A", mesto: "Maribor");
            baza.Dodaj("B", mesto: "Celje");
            baza.Dodaj("C", mesto: "Maribor");
            baza.Dodaj("D", mesto: "Koper", aktiven: false);
            var service = new ProstorService(baza.Kontekst);

            var mesta = await service.PridobiMestaAsync();

            CollectionAssert.AreEqual(new List<string> { "Celje", "Maribor" }, mesta.ToList());
        }
    }
}
