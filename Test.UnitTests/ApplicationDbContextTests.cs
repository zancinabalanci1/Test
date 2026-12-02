using Microsoft.EntityFrameworkCore;
using Test.Models;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class ApplicationDbContextTests
    {
        [TestMethod]
        public void Test_Rezervacije_ShraniRezervacijoZaProstor()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var zacetek = new DateTime(2026, 12, 10, 18, 0, 0);

            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = "uporabnik-1",
                Zacetek = zacetek,
                Konec = zacetek.AddHours(2),
                Status = StatusRezervacije.Potrjena
            });
            baza.Kontekst.SaveChanges();

            var shranjena = baza.Kontekst.Rezervacije
                .Include(r => r.SportniProstor)
                .Single();

            Assert.AreEqual("Dvorana", shranjena.SportniProstor?.Naziv);
            Assert.AreEqual("uporabnik-1", shranjena.UporabnikId);
            Assert.AreEqual(zacetek, shranjena.Zacetek);
            Assert.AreEqual(zacetek.AddHours(2), shranjena.Konec);
            Assert.AreEqual(StatusRezervacije.Potrjena, shranjena.Status);
        }

        [TestMethod]
        public void Test_SportniProstori_BrisanjeProstora_IzbriseTudiRezervacije()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = "uporabnik-1",
                Zacetek = DateTime.Today,
                Konec = DateTime.Today.AddHours(1)
            });
            baza.Kontekst.SaveChanges();

            baza.Kontekst.SportniProstori.Remove(prostor);
            baza.Kontekst.SaveChanges();

            Assert.AreEqual(0, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        public void Test_CenaNaUro_DecimalnaCenaSeOhrani()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana", cena: 12.5m);
            baza.Kontekst.ChangeTracker.Clear();

            var prebran = baza.Kontekst.SportniProstori.Single(p => p.Id == prostor.Id);

            Assert.AreEqual(12.5m, prebran.CenaNaUro);
        }
    }
}
