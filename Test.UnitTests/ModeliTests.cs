using System.ComponentModel.DataAnnotations;
using Test.Models;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class ModeliTests
    {
        private enum TestniEnum
        {
            BrezAtributa = 0,

            [Display(Description = "Samo opis, brez imena")]
            BrezImena = 1
        }

        // ---------- EnumExtensions.PrikaznoIme ----------

        [TestMethod]
        public void Test_PrikaznoIme_ZDisplayAtributom_VrneSlovenskoIme()
        {
            Assert.AreEqual("Nogometno igrišče", TipProstora.NogometnoIgrisce.PrikaznoIme());
            Assert.AreEqual("Ni obdelana", StatusRezervacije.NeObdelana.PrikaznoIme());
        }

        [TestMethod]
        public void Test_PrikaznoIme_BrezAtributa_VrneImeVrednosti()
        {
            Assert.AreEqual("BrezAtributa", TestniEnum.BrezAtributa.PrikaznoIme());
        }

        [TestMethod]
        public void Test_PrikaznoIme_AtributBrezImena_VrneImeVrednosti()
        {
            Assert.AreEqual("BrezImena", TestniEnum.BrezImena.PrikaznoIme());
        }

        [TestMethod]
        public void Test_PrikaznoIme_NedefiniranaVrednost_VrneStevilko()
        {
            Assert.AreEqual("99", ((TipProstora)99).PrikaznoIme());
        }

        // ---------- TipProstoraExtensions.Ikona ----------

        [TestMethod]
        [DataRow(TipProstora.Telovadnica, "bi-house-door")]
        [DataRow(TipProstora.SportnaDvorana, "bi-building")]
        [DataRow(TipProstora.NogometnoIgrisce, "bi-dribbble")]
        [DataRow(TipProstora.KosarkarskoIgrisce, "bi-dribbble")]
        [DataRow(TipProstora.TeniskoIgrisce, "bi-circle")]
        [DataRow(TipProstora.OdbojkarskoIgrisce, "bi-sun")]
        [DataRow(TipProstora.Fitnes, "bi-heart-pulse")]
        [DataRow(TipProstora.Bazen, "bi-water")]
        [DataRow((TipProstora)99, "bi-geo-alt")]
        public void Test_Ikona_VrneUstreznoIkono(TipProstora tip, string pricakovano)
        {
            Assert.AreEqual(pricakovano, tip.Ikona());
        }

        // ---------- SportniProstor ----------

        [TestMethod]
        public void Test_DelovniCasOpis_VrneOblikovanCas()
        {
            var prostor = new SportniProstor
            {
                DelovniCasOd = new TimeOnly(7, 5),
                DelovniCasDo = new TimeOnly(21, 30)
            };

            Assert.AreEqual("07:05 – 21:30", prostor.DelovniCasOpis);
        }

        [TestMethod]
        public void Test_SportniProstor_PrivzeteVrednosti()
        {
            var prostor = new SportniProstor();

            Assert.IsTrue(prostor.Aktiven);
            Assert.AreEqual("08:00 – 22:00", prostor.DelovniCasOpis);
            Assert.AreEqual(0, prostor.Rezervacije.Count);
        }

        [TestMethod]
        public void Test_SportniProstor_ManjkajociObvezniPodatki_NiVeljaven()
        {
            var prostor = new SportniProstor { Kapaciteta = 0, CenaNaUro = -1m };
            var napake = new List<ValidationResult>();

            var veljaven = Validator.TryValidateObject(prostor, new ValidationContext(prostor), napake, validateAllProperties: true);

            Assert.IsFalse(veljaven);
            var polja = napake.SelectMany(n => n.MemberNames).ToList();
            CollectionAssert.Contains(polja, nameof(SportniProstor.Naziv));
            CollectionAssert.Contains(polja, nameof(SportniProstor.Naslov));
            CollectionAssert.Contains(polja, nameof(SportniProstor.Mesto));
            CollectionAssert.Contains(polja, nameof(SportniProstor.Kapaciteta));
            CollectionAssert.Contains(polja, nameof(SportniProstor.CenaNaUro));
        }

        // ---------- Rezervacija ----------

        [TestMethod]
        public void Test_Rezervacija_NovaRezervacija_JeNeobdelana()
        {
            var pred = DateTime.UtcNow;

            var rezervacija = new Rezervacija();

            Assert.AreEqual(StatusRezervacije.NeObdelana, rezervacija.Status);
            Assert.IsTrue(rezervacija.Ustvarjeno >= pred);
        }

        // ---------- IskanjeProstorov.ImaPogoje ----------

        [TestMethod]
        public void Test_ImaPogoje_BrezPogojev_VrneFalse()
        {
            Assert.IsFalse(new IskanjeProstorov().ImaPogoje);
            Assert.IsFalse(new IskanjeProstorov { Iskanje = "   ", Mesto = "" }.ImaPogoje);
        }

        [TestMethod]
        public void Test_ImaPogoje_ZEnimPogojem_VrneTrue()
        {
            Assert.IsTrue(new IskanjeProstorov { Iskanje = "tabor" }.ImaPogoje);
            Assert.IsTrue(new IskanjeProstorov { Mesto = "Maribor" }.ImaPogoje);
            Assert.IsTrue(new IskanjeProstorov { Tip = TipProstora.Bazen }.ImaPogoje);
            Assert.IsTrue(new IskanjeProstorov { MaxCena = 10m }.ImaPogoje);
            Assert.IsTrue(new IskanjeProstorov { MinKapaciteta = 5 }.ImaPogoje);
        }
    }
}
