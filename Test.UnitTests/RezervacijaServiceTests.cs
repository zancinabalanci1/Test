using Test.Models;
using Test.Services;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class RezervacijaServiceTests
    {
        // Ponedeljek, 14. 12. 2026 ob 10:30.
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 30, 0);
        private static readonly DateOnly Danes = DateOnly.FromDateTime(Zdaj);
        private static readonly DateOnly Jutri = Danes.AddDays(1);

        private static RezervacijaService UstvariStoritev(TestnaBaza baza) =>
            new(baza.Kontekst, new FiksniCas(Zdaj));

        private static void DodajRezervacijo(TestnaBaza baza, int prostorId, DateTime zacetek,
            StatusRezervacije status = StatusRezervacije.NeObdelana)
        {
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostorId,
                UporabnikId = "drug-uporabnik",
                Zacetek = zacetek,
                Konec = zacetek.AddHours(1),
                Status = status
            });
            baza.Kontekst.SaveChanges();
        }

        private static Termin NajdiTermin(Test.ViewModels.KoledarViewModel koledar, DateOnly dan, int ura) =>
            koledar.Dnevi.Single(d => d.Datum == dan).Termini.Single(t => t.Zacetek.Hour == ura);

        // ---------- PridobiKoledarAsync (US-11) ----------

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_NeobstojecProstor_VrneNull()
        {
            using var baza = new TestnaBaza();

            var koledar = await UstvariStoritev(baza).PridobiKoledarAsync(999, Danes);

            Assert.IsNull(koledar);
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_NeaktivenProstor_VrneNull()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Zaprt", aktiven: false);

            var koledar = await UstvariStoritev(baza).PridobiKoledarAsync(prostor.Id, Danes);

            Assert.IsNull(koledar);
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_NicDni_VrzeIzjemo()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
                () => UstvariStoritev(baza).PridobiKoledarAsync(prostor.Id, Danes, 0));
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_VrneSedemDniInVseUreDelovnegaCasa()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana"); // privzeti delovni čas 08:00–22:00

            var koledar = await UstvariStoritev(baza).PridobiKoledarAsync(prostor.Id, Jutri);

            Assert.IsNotNull(koledar);
            Assert.AreEqual("Dvorana", koledar.Prostor.Naziv);
            Assert.AreEqual(Jutri, koledar.ZacetniDan);
            Assert.AreEqual(7, koledar.Dnevi.Count);
            Assert.AreEqual(Jutri, koledar.Dnevi[0].Datum);
            Assert.AreEqual(Jutri.AddDays(6), koledar.Dnevi[6].Datum);
            Assert.AreEqual(14, koledar.Ure.Count);
            Assert.AreEqual(new TimeOnly(8, 0), koledar.Ure[0]);
            Assert.AreEqual(new TimeOnly(21, 0), koledar.Ure[^1]);
            Assert.AreEqual(Jutri.AddDays(-7), koledar.PrejsnjiTeden);
            Assert.AreEqual(Jutri.AddDays(7), koledar.NaslednjiTeden);
            Assert.IsTrue(koledar.Dnevi.All(d => d.Termini.All(t => t.Konec == t.Zacetek.AddHours(1))));
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_TerminiPredZdajSoPretekli()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var koledar = await UstvariStoritev(baza).PridobiKoledarAsync(prostor.Id, Danes);

            Assert.IsNotNull(koledar);
            Assert.AreEqual(StanjeTermina.Pretekel, NajdiTermin(koledar, Danes, 8).Stanje);
            Assert.AreEqual(StanjeTermina.Pretekel, NajdiTermin(koledar, Danes, 10).Stanje);
            Assert.AreEqual(StanjeTermina.Prost, NajdiTermin(koledar, Danes, 11).Stanje);
            Assert.IsTrue(NajdiTermin(koledar, Danes, 11).JeProst);
            Assert.IsFalse(NajdiTermin(koledar, Danes, 10).JeProst);
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_AktivneRezervacijeZasedejoTermin()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var drugProstor = baza.Dodaj("Drug prostor");
            var jutri = Jutri.ToDateTime(TimeOnly.MinValue);
            DodajRezervacijo(baza, prostor.Id, jutri.AddHours(12), StatusRezervacije.NeObdelana);
            DodajRezervacijo(baza, prostor.Id, jutri.AddHours(14), StatusRezervacije.Potrjena);
            DodajRezervacijo(baza, prostor.Id, jutri.AddHours(16), StatusRezervacije.Zavrnjena);
            DodajRezervacijo(baza, prostor.Id, jutri.AddHours(17), StatusRezervacije.Preklicana);
            DodajRezervacijo(baza, drugProstor.Id, jutri.AddHours(18));

            var koledar = await UstvariStoritev(baza).PridobiKoledarAsync(prostor.Id, Danes);

            Assert.IsNotNull(koledar);
            Assert.AreEqual(StanjeTermina.Zaseden, NajdiTermin(koledar, Jutri, 12).Stanje);
            Assert.AreEqual(StanjeTermina.Zaseden, NajdiTermin(koledar, Jutri, 14).Stanje);
            Assert.AreEqual(StanjeTermina.Prost, NajdiTermin(koledar, Jutri, 13).Stanje);
            Assert.AreEqual(StanjeTermina.Prost, NajdiTermin(koledar, Jutri, 16).Stanje);
            Assert.AreEqual(StanjeTermina.Prost, NajdiTermin(koledar, Jutri, 17).Stanje);
            Assert.AreEqual(StanjeTermina.Prost, NajdiTermin(koledar, Jutri, 18).Stanje);
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_PrejsnjiTedenSamoZaPrihodnjeTedne()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var service = UstvariStoritev(baza);

            var danes = await service.PridobiKoledarAsync(prostor.Id, Danes);
            var cezTeden = await service.PridobiKoledarAsync(prostor.Id, Danes.AddDays(7));

            Assert.IsFalse(danes!.ImaPrejsnjiTeden);
            Assert.IsTrue(cezTeden!.ImaPrejsnjiTeden);
        }

        [TestMethod]
        public async Task Test_PridobiKoledarAsync_KratekDelovniCas_BrezTerminov()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            prostor.DelovniCasOd = new TimeOnly(10, 0);
            prostor.DelovniCasDo = new TimeOnly(10, 30);
            baza.Kontekst.SaveChanges();

            var koledar = await UstvariStoritev(baza).PridobiKoledarAsync(prostor.Id, Jutri, 1);

            Assert.IsNotNull(koledar);
            Assert.AreEqual(1, koledar.Dnevi.Count);
            Assert.AreEqual(0, koledar.Ure.Count);
        }

        // ---------- UstvariAsync (US-12) ----------

        [TestMethod]
        public async Task Test_UstvariAsync_ProstTermin_ShraniRezervacijo()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var zacetek = Jutri.ToDateTime(new TimeOnly(18, 0));

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, zacetek, "uporabnik-1");

            Assert.IsTrue(rezultat.Uspeh);
            Assert.IsNull(rezultat.Napaka);
            Assert.IsNotNull(rezultat.Rezervacija);
            Assert.AreEqual("Dvorana", rezultat.Rezervacija.SportniProstor?.Naziv);

            var shranjena = baza.Kontekst.Rezervacije.Single();
            Assert.AreEqual(prostor.Id, shranjena.SportniProstorId);
            Assert.AreEqual("uporabnik-1", shranjena.UporabnikId);
            Assert.AreEqual(zacetek, shranjena.Zacetek);
            Assert.AreEqual(zacetek.AddHours(1), shranjena.Konec);
            Assert.AreEqual(StatusRezervacije.NeObdelana, shranjena.Status);
            Assert.AreEqual(Zdaj, shranjena.Ustvarjeno);
        }

        [TestMethod]
        public async Task Test_UstvariAsync_ZadnjiTerminDneva_JeDovoljen()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(21, 0)), "u1");

            Assert.IsTrue(rezultat.Uspeh);
        }

        [TestMethod]
        public async Task Test_UstvariAsync_NeobstojecProstor_VrneNapako()
        {
            using var baza = new TestnaBaza();

            var rezultat = await UstvariStoritev(baza).UstvariAsync(999, Jutri.ToDateTime(new TimeOnly(18, 0)), "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Izbrani športni prostor ne obstaja.", rezultat.Napaka);
            Assert.IsNull(rezultat.Rezervacija);
        }

        [TestMethod]
        [DataRow(7, 0)]   // pred odprtjem
        [DataRow(22, 0)]  // ob zaprtju (termin bi trajal do 23:00)
        [DataRow(12, 30)] // ne ob polni uri
        public async Task Test_UstvariAsync_NeveljavenTermin_VrneNapako(int ura, int minuta)
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(ura, minuta)), "u1");

            Assert.IsFalse(rezultat.Uspeh);
            StringAssert.Contains(rezultat.Napaka, "delovnem času");
            Assert.AreEqual(0, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        public async Task Test_UstvariAsync_TerminVPreteklosti_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Danes.ToDateTime(new TimeOnly(9, 0)), "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Termina v preteklosti ni mogoče rezervirati.", rezultat.Napaka);
        }

        [TestMethod]
        public async Task Test_UstvariAsync_ZasedenTermin_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var zacetek = Jutri.ToDateTime(new TimeOnly(18, 0));
            DodajRezervacijo(baza, prostor.Id, zacetek, StatusRezervacije.Potrjena);

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, zacetek, "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Izbrani termin je že zaseden. Izberite drug termin.", rezultat.Napaka);
            Assert.AreEqual(1, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        public async Task Test_UstvariAsync_TerminPoPreklicu_JeSpetProst()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var zacetek = Jutri.ToDateTime(new TimeOnly(18, 0));
            DodajRezervacijo(baza, prostor.Id, zacetek, StatusRezervacije.Preklicana);

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, zacetek, "u1");

            Assert.IsTrue(rezultat.Uspeh);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        public async Task Test_UstvariAsync_BrezUporabnika_VrzeIzjemo(string uporabnikId)
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(18, 0)), uporabnikId));
        }

        // ---------- PridobiAsync ----------

        [TestMethod]
        public async Task Test_PridobiAsync_ObstojecaRezervacija_VrneRezervacijoSProstorom()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var service = UstvariStoritev(baza);
            var ustvarjena = await service.UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(18, 0)), "u1");

            var rezervacija = await service.PridobiAsync(ustvarjena.Rezervacija!.Id);

            Assert.IsNotNull(rezervacija);
            Assert.AreEqual("Dvorana", rezervacija.SportniProstor?.Naziv);
        }

        [TestMethod]
        public async Task Test_PridobiAsync_NeobstojecaRezervacija_VrneNull()
        {
            using var baza = new TestnaBaza();

            Assert.IsNull(await UstvariStoritev(baza).PridobiAsync(42));
        }

        // ---------- SlovenskiCas ----------

        [TestMethod]
        public void Test_NajdiCasovniPas_Ljubljana_VrneSrednjeevropskiCas()
        {
            var pas = SlovenskiCas.NajdiCasovniPas(SlovenskiCas.IdCasovnegaPasu);

            Assert.AreEqual(TimeSpan.FromHours(1), pas.BaseUtcOffset);
            Assert.AreEqual(TimeSpan.FromHours(1), new SlovenskiCas().LocalTimeZone.BaseUtcOffset);
        }

        [TestMethod]
        public void Test_NajdiCasovniPas_NeobstojecPas_VrneLokalniPas()
        {
            Assert.AreEqual(TimeZoneInfo.Local, SlovenskiCas.NajdiCasovniPas("Ne/Obstaja"));
        }
    }
}
