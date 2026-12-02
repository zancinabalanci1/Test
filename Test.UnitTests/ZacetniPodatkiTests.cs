using Test.Data;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class ZacetniPodatkiTests
    {
        [TestMethod]
        public void Test_Napolni_PraznaBaza_DodaZacetnePodatke()
        {
            using var baza = new TestnaBaza();

            ZacetniPodatki.Napolni(baza.Kontekst);

            Assert.AreEqual(ZacetniPodatki.Prostori().Count, baza.Kontekst.SportniProstori.Count());
        }

        [TestMethod]
        public void Test_Napolni_DvakratZapored_NePodvojiPodatkov()
        {
            using var baza = new TestnaBaza();

            ZacetniPodatki.Napolni(baza.Kontekst);
            ZacetniPodatki.Napolni(baza.Kontekst);

            Assert.AreEqual(ZacetniPodatki.Prostori().Count, baza.Kontekst.SportniProstori.Count());
        }

        [TestMethod]
        public void Test_Napolni_BazaZeImaProstore_NicNeDoda()
        {
            using var baza = new TestnaBaza();
            baza.Dodaj("Obstojeci");

            ZacetniPodatki.Napolni(baza.Kontekst);

            Assert.AreEqual(1, baza.Kontekst.SportniProstori.Count());
        }

        [TestMethod]
        public void Test_Napolni_NullKontekst_VrzeIzjemo()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => ZacetniPodatki.Napolni(null!));
        }

        [TestMethod]
        public void Test_Prostori_VsiZacetniProstoriSoVeljavni()
        {
            foreach (var prostor in ZacetniPodatki.Prostori())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(prostor.Naziv));
                Assert.IsFalse(string.IsNullOrWhiteSpace(prostor.Mesto));
                Assert.IsTrue(prostor.Kapaciteta > 0);
                Assert.IsTrue(prostor.CenaNaUro >= 0);
                Assert.IsTrue(prostor.DelovniCasOd < prostor.DelovniCasDo);
            }
        }
    }
}
