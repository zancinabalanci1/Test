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
            Assert.AreEqual("Izbrana ura je danes že minila. Izberite poznejši termin.", rezultat.Napaka);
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
            Assert.AreEqual(RezervacijaService.ZasedenTermin, rezultat.Napaka);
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

        // ---------- PridobiMojeRezervacijeAsync (US-15) ----------

        private static Rezervacija DodajRezervacijoUporabnika(TestnaBaza baza, int prostorId, string uporabnikId,
            DateTime zacetek, StatusRezervacije status = StatusRezervacije.NeObdelana)
        {
            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostorId,
                UporabnikId = uporabnikId,
                Zacetek = zacetek,
                Konec = zacetek.AddHours(1),
                Status = status
            };
            baza.Kontekst.Rezervacije.Add(rezervacija);
            baza.Kontekst.SaveChanges();
            return rezervacija;
        }

        [TestMethod]
        public async Task Test_PridobiMojeRezervacijeAsync_LociPrihajajoceInZakljucene()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var jutri18 = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Jutri.ToDateTime(new TimeOnly(18, 0)));
            var cezTeden = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Jutri.AddDays(7).ToDateTime(new TimeOnly(9, 0)), StatusRezervacije.Potrjena);
            var jutri10 = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Jutri.ToDateTime(new TimeOnly(10, 0)));
            var vceraj = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Danes.AddDays(-1).ToDateTime(new TimeOnly(18, 0)), StatusRezervacije.Potrjena);
            var preklicana = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Jutri.ToDateTime(new TimeOnly(12, 0)), StatusRezervacije.Preklicana);
            var zavrnjena = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Jutri.ToDateTime(new TimeOnly(13, 0)), StatusRezervacije.Zavrnjena);
            var danesZjutraj = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Danes.ToDateTime(new TimeOnly(9, 0)));
            DodajRezervacijoUporabnika(baza, prostor.Id, "drug-uporabnik", Jutri.ToDateTime(new TimeOnly(15, 0)));

            var moje = await UstvariStoritev(baza).PridobiMojeRezervacijeAsync("u1");

            CollectionAssert.AreEqual(
                new[] { jutri10.Id, jutri18.Id, cezTeden.Id },
                moje.Prihajajoce.Select(r => r.Id).ToArray());
            CollectionAssert.AreEqual(
                new[] { zavrnjena.Id, preklicana.Id, danesZjutraj.Id, vceraj.Id },
                moje.Zakljucene.Select(r => r.Id).ToArray());
            Assert.AreEqual("Dvorana", moje.Prihajajoce[0].SportniProstor?.Naziv);
            Assert.IsFalse(moje.NimaRezervacij);
        }

        [TestMethod]
        public async Task Test_PridobiMojeRezervacijeAsync_BrezRezervacij_VrnePrazno()
        {
            using var baza = new TestnaBaza();

            var moje = await UstvariStoritev(baza).PridobiMojeRezervacijeAsync("u1");

            Assert.AreEqual(0, moje.Prihajajoce.Count);
            Assert.AreEqual(0, moje.Zakljucene.Count);
            Assert.IsTrue(moje.NimaRezervacij);
        }

        [TestMethod]
        public async Task Test_PridobiMojeRezervacijeAsync_BrezUporabnika_VrzeIzjemo()
        {
            using var baza = new TestnaBaza();

            await Assert.ThrowsExactlyAsync<ArgumentException>(() => UstvariStoritev(baza).PridobiMojeRezervacijeAsync(" "));
        }

        // ---------- PrekliciAsync (US-14) ----------

        [TestMethod]
        public async Task Test_PrekliciAsync_PrihajajocaRezervacija_SprostiTermin()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var zacetek = Jutri.ToDateTime(new TimeOnly(18, 0));
            var rezervacija = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", zacetek, StatusRezervacije.Potrjena);
            var service = UstvariStoritev(baza);

            var rezultat = await service.PrekliciAsync(rezervacija.Id, "u1");

            Assert.IsTrue(rezultat.Uspeh);
            Assert.AreEqual("Dvorana", rezultat.Rezervacija?.SportniProstor?.Naziv);
            Assert.AreEqual(StatusRezervacije.Preklicana, baza.Kontekst.Rezervacije.Single().Status);

            // Termin je v koledarju spet prost.
            var koledar = await service.PridobiKoledarAsync(prostor.Id, Jutri, 1);
            Assert.AreEqual(StanjeTermina.Prost, NajdiTermin(koledar!, Jutri, 18).Stanje);
        }

        [TestMethod]
        public async Task Test_PrekliciAsync_NeobstojecaRezervacija_VrneNapako()
        {
            using var baza = new TestnaBaza();

            var rezultat = await UstvariStoritev(baza).PrekliciAsync(999, "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Rezervacija ne obstaja.", rezultat.Napaka);
        }

        [TestMethod]
        public async Task Test_PrekliciAsync_TujaRezervacija_VrneNapakoInJeNeSpremeni()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var rezervacija = DodajRezervacijoUporabnika(baza, prostor.Id, "nekdo-drug", Jutri.ToDateTime(new TimeOnly(18, 0)));

            var rezultat = await UstvariStoritev(baza).PrekliciAsync(rezervacija.Id, "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Rezervacija ne obstaja.", rezultat.Napaka);
            Assert.AreEqual(StatusRezervacije.NeObdelana, baza.Kontekst.Rezervacije.Single().Status);
        }

        [TestMethod]
        [DataRow(StatusRezervacije.Preklicana)]
        [DataRow(StatusRezervacije.Zavrnjena)]
        public async Task Test_PrekliciAsync_ZePreklicanaAliZavrnjena_VrneNapako(StatusRezervacije status)
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var rezervacija = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Jutri.ToDateTime(new TimeOnly(18, 0)), status);

            var rezultat = await UstvariStoritev(baza).PrekliciAsync(rezervacija.Id, "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Ta rezervacija je že preklicana ali zavrnjena.", rezultat.Napaka);
        }

        [TestMethod]
        public async Task Test_PrekliciAsync_ZeZacetaRezervacija_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var rezervacija = DodajRezervacijoUporabnika(baza, prostor.Id, "u1", Danes.ToDateTime(new TimeOnly(10, 0)));

            var rezultat = await UstvariStoritev(baza).PrekliciAsync(rezervacija.Id, "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Rezervacije, ki se je že začela, ni mogoče preklicati.", rezultat.Napaka);
            Assert.AreEqual(StatusRezervacije.NeObdelana, baza.Kontekst.Rezervacije.Single().Status);
        }

        [TestMethod]
        public async Task Test_PrekliciAsync_BrezUporabnika_VrzeIzjemo()
        {
            using var baza = new TestnaBaza();

            await Assert.ThrowsExactlyAsync<ArgumentException>(() => UstvariStoritev(baza).PrekliciAsync(1, ""));
        }

        // ---------- MojeRezervacijeViewModel ----------

        [TestMethod]
        public void Test_NimaRezervacij_SamoZgodovina_VrneFalse()
        {
            var model = new Test.ViewModels.MojeRezervacijeViewModel { Zakljucene = [new Rezervacija()] };

            Assert.IsFalse(model.NimaRezervacij);
        }

        // ---------- StatusRezervacijeExtensions ----------

        [TestMethod]
        [DataRow(StatusRezervacije.NeObdelana, "Čaka na potrditev", "text-bg-warning")]
        [DataRow(StatusRezervacije.Potrjena, "Potrjena", "text-bg-success")]
        [DataRow(StatusRezervacije.Zavrnjena, "Zavrnjena", "text-bg-danger")]
        [DataRow(StatusRezervacije.Preklicana, "Preklicana", "text-bg-secondary")]
        [DataRow((StatusRezervacije)99, "99", "text-bg-secondary")]
        public void Test_Opis_BarvaZnacke_VrneBesediloInBarvo(StatusRezervacije status, string opis, string barva)
        {
            Assert.AreEqual(opis, status.Opis());
            Assert.AreEqual(barva, status.BarvaZnacke());
        }

        // ---------- US-18: termini v preteklosti ----------

        [TestMethod]
        public async Task Test_UstvariAsync_DatumVPreteklosti_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Danes.AddDays(-1).ToDateTime(new TimeOnly(18, 0)), "u1");

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Izbrani datum je v preteklosti. Rezervirate lahko samo prihodnje termine.", rezultat.Napaka);
            Assert.AreEqual(0, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        public async Task Test_UstvariAsync_DanesPoznejsaUra_JeDovoljena()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Danes.ToDateTime(new TimeOnly(11, 0)), "u1");

            Assert.IsTrue(rezultat.Uspeh);
        }

        // ---------- US-19: omejevanje trajanja ----------

        [TestMethod]
        public async Task Test_UstvariAsync_DveUri_ShraniRezervacijoZDvemaUrama()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana"); // privzeto največ 2 uri
            var zacetek = Jutri.ToDateTime(new TimeOnly(18, 0));

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, zacetek, "u1", 2);

            Assert.IsTrue(rezultat.Uspeh);
            Assert.AreEqual(zacetek.AddHours(2), baza.Kontekst.Rezervacije.Single().Konec);
        }

        [TestMethod]
        public async Task Test_UstvariAsync_PredolgoTrajanje_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(12, 0)), "u1", 3);

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Najdaljše dovoljeno trajanje rezervacije za ta prostor je 2 uri.", rezultat.Napaka);
            Assert.AreEqual(0, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-1)]
        public async Task Test_UstvariAsync_TrajanjeManjKotEnaUra_VrneNapako(int trajanje)
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(12, 0)), "u1", trajanje);

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Trajanje rezervacije mora biti vsaj 1 ura.", rezultat.Napaka);
        }

        [TestMethod]
        public async Task Test_UstvariAsync_KonecPoZaprtju_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana"); // zapre ob 22:00

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(21, 0)), "u1", 2);

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual("Rezervacija se mora končati do zaprtja prostora (22:00).", rezultat.Napaka);
        }

        [TestMethod]
        public async Task Test_UstvariAsync_DrugaUraZasedena_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            DodajRezervacijo(baza, prostor.Id, Jutri.ToDateTime(new TimeOnly(19, 0)));

            var rezultat = await UstvariStoritev(baza).UstvariAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(18, 0)), "u1", 2);

            Assert.IsFalse(rezultat.Uspeh);
            Assert.AreEqual(RezervacijaService.ZasedenTermin, rezultat.Napaka);
        }

        // ---------- PripraviRezervacijoAsync ----------

        private static SportniProstor DodajProstorZMaksimumom(TestnaBaza baza, int najdaljseUr)
        {
            var prostor = baza.Dodaj("Dvorana");
            prostor.NajdaljseTrajanjeUr = najdaljseUr;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijoAsync_ProstTermin_VrneVsaDovoljenaTrajanja()
        {
            using var baza = new TestnaBaza();
            var prostor = DodajProstorZMaksimumom(baza, 4);
            var zacetek = Jutri.ToDateTime(new TimeOnly(12, 0));

            var model = await UstvariStoritev(baza).PripraviRezervacijoAsync(prostor.Id, zacetek);

            Assert.IsNotNull(model);
            Assert.IsNull(model.Napaka);
            Assert.AreEqual(zacetek, model.Zacetek);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, model.MoznaTrajanja.ToArray());
            Assert.AreEqual(80m, model.Cena(4));
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijoAsync_NaslednjaUraZasedena_OmejiTrajanje()
        {
            using var baza = new TestnaBaza();
            var prostor = DodajProstorZMaksimumom(baza, 4);
            DodajRezervacijo(baza, prostor.Id, Jutri.ToDateTime(new TimeOnly(14, 0)), StatusRezervacije.Potrjena);

            var model = await UstvariStoritev(baza).PripraviRezervacijoAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(12, 0)));

            CollectionAssert.AreEqual(new[] { 1, 2 }, model!.MoznaTrajanja.ToArray());
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijoAsync_PredZaprtjem_OmejiTrajanje()
        {
            using var baza = new TestnaBaza();
            var prostor = DodajProstorZMaksimumom(baza, 4);

            var model = await UstvariStoritev(baza).PripraviRezervacijoAsync(prostor.Id, Jutri.ToDateTime(new TimeOnly(20, 0)));

            CollectionAssert.AreEqual(new[] { 1, 2 }, model!.MoznaTrajanja.ToArray());
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijoAsync_ZasedenTermin_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");
            var zacetek = Jutri.ToDateTime(new TimeOnly(18, 0));
            DodajRezervacijo(baza, prostor.Id, zacetek);

            var model = await UstvariStoritev(baza).PripraviRezervacijoAsync(prostor.Id, zacetek);

            Assert.IsNotNull(model);
            Assert.AreEqual(RezervacijaService.ZasedenTermin, model.Napaka);
            Assert.AreEqual(0, model.MoznaTrajanja.Count);
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijoAsync_PreteklaUra_VrneNapako()
        {
            using var baza = new TestnaBaza();
            var prostor = baza.Dodaj("Dvorana");

            var model = await UstvariStoritev(baza).PripraviRezervacijoAsync(prostor.Id, Danes.ToDateTime(new TimeOnly(9, 0)));

            Assert.AreEqual("Izbrana ura je danes že minila. Izberite poznejši termin.", model?.Napaka);
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijoAsync_NeobstojecProstor_VrneNull()
        {
            using var baza = new TestnaBaza();

            Assert.IsNull(await UstvariStoritev(baza).PripraviRezervacijoAsync(999, Jutri.ToDateTime(new TimeOnly(12, 0))));
        }

        // ---------- SlovenskaBesedila ----------

        [TestMethod]
        [DataRow(1, "1 ura")]
        [DataRow(2, "2 uri")]
        [DataRow(3, "3 ure")]
        [DataRow(4, "4 ure")]
        [DataRow(5, "5 ur")]
        [DataRow(12, "12 ur")]
        [DataRow(101, "101 ura")]
        public void Test_Ure_VrnePravilnoObliko(int stevilo, string pricakovano)
        {
            Assert.AreEqual(pricakovano, SlovenskaBesedila.Ure(stevilo));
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
