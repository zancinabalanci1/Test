using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class UpravljanjeProstorovServiceTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Janez = new("janez", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static UpravljanjeProstorovService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Dodaj(TestnaBaza baza, string naziv, string? upravljalec, bool aktiven = true)
        {
            var prostor = baza.Dodaj(naziv, aktiven: aktiven);
            prostor.UpravljalecId = upravljalec;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static ProstorPodatki Podatki(string naziv = "Nova dvorana") => new()
        {
            Naziv = "  " + naziv + " ",
            Opis = "   ",
            Naslov = " Glavna 1 ",
            Mesto = " Celje ",
            Tip = TipProstora.SportnaDvorana,
            Kapaciteta = 120,
            CenaNaUro = 45.5m,
            DelovniCasOd = new TimeOnly(9, 0),
            DelovniCasDo = new TimeOnly(21, 0),
            NajdaljseTrajanjeUr = 3,
            SlikaUrl = null,
            Aktiven = true
        };

        private static void DodajRezervacijo(TestnaBaza baza, SportniProstor prostor, int cezDni, StatusRezervacije status)
        {
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = "ana",
                Zacetek = Zdaj.AddDays(cezDni),
                Konec = Zdaj.AddDays(cezDni).AddHours(1),
                Status = status
            });
            baza.Kontekst.SaveChanges();
        }

        // ---------- Izvajalec ----------

        [TestMethod]
        public void Test_Izvajalec_IzPrijavljenegaUporabnika()
        {
            var admin = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "a1"), new Claim(ClaimTypes.Role, Vloge.Administrator)], "Test"));

            Assert.AreEqual(new Izvajalec("a1", true), Izvajalec.Iz(admin));
            Assert.AreEqual(new Izvajalec(string.Empty, false), Izvajalec.Iz(new ClaimsPrincipal(new ClaimsIdentity())));
        }

        // ---------- Moji prostori ----------

        [TestMethod]
        public async Task Test_MojiProstoriAsync_UpravljalecVidiSvojeTudiNeaktivne()
        {
            using var baza = new TestnaBaza();
            Dodaj(baza, "Zeleno igrišče", "marko", aktiven: false);
            Dodaj(baza, "Bazen", "marko");
            Dodaj(baza, "Tuja dvorana", "janez");

            var prostori = await Service(baza).MojiProstoriAsync(Marko);

            CollectionAssert.AreEqual(new[] { "Bazen", "Zeleno igrišče" }, prostori.Select(p => p.Naziv).ToArray());
        }

        [TestMethod]
        public async Task Test_MojiProstoriAsync_AdministratorVidiVse()
        {
            using var baza = new TestnaBaza();
            Dodaj(baza, "A", "marko");
            Dodaj(baza, "B", "janez");
            Dodaj(baza, "C", null);

            Assert.HasCount(3, await Service(baza).MojiProstoriAsync(Admin));
        }

        // ---------- Pridobi in pravice (US-21) ----------

        [TestMethod]
        public async Task Test_PridobiAsync_NeobstojecProstor()
        {
            using var baza = new TestnaBaza();

            Assert.AreSame(RezultatProstora.Neobstojec, await Service(baza).PridobiAsync(999, Marko));
        }

        [TestMethod]
        public async Task Test_PridobiAsync_TujProstor_Prepovedano()
        {
            using var baza = new TestnaBaza();
            var prostor = Dodaj(baza, "Tuja dvorana", "janez");

            var rezultat = await Service(baza).PridobiAsync(prostor.Id, Marko);

            Assert.AreEqual(IzidProstora.Prepovedano, rezultat.Izid);
            Assert.AreEqual("Ta prostor upravlja drug upravljalec.", rezultat.Sporocilo);
            Assert.IsNull(rezultat.Prostor);
        }

        [TestMethod]
        public async Task Test_PridobiAsync_SvojProstorInAdministrator_Uspeh()
        {
            using var baza = new TestnaBaza();
            var prostor = Dodaj(baza, "Moja dvorana", "marko");

            Assert.AreEqual(prostor.Id, (await Service(baza).PridobiAsync(prostor.Id, Marko)).Prostor?.Id);
            Assert.AreEqual(IzidProstora.Uspeh, (await Service(baza).PridobiAsync(prostor.Id, Admin)).Izid);
        }

        // ---------- Dodajanje (US-20) ----------

        [TestMethod]
        public async Task Test_UstvariAsync_ShraniProstorZUpravljalcem()
        {
            using var baza = new TestnaBaza();

            var prostor = await Service(baza).UstvariAsync(Podatki(), Marko);

            var shranjen = baza.Kontekst.SportniProstori.Single();
            Assert.AreEqual(prostor.Id, shranjen.Id);
            Assert.AreEqual("marko", shranjen.UpravljalecId);
            Assert.AreEqual("Nova dvorana", shranjen.Naziv);
            Assert.AreEqual("Glavna 1", shranjen.Naslov);
            Assert.AreEqual("Celje", shranjen.Mesto);
            Assert.IsNull(shranjen.Opis);
            Assert.IsNull(shranjen.SlikaUrl);
            Assert.AreEqual(TipProstora.SportnaDvorana, shranjen.Tip);
            Assert.AreEqual(120, shranjen.Kapaciteta);
            Assert.AreEqual(45.5m, shranjen.CenaNaUro);
            Assert.AreEqual(new TimeOnly(21, 0), shranjen.DelovniCasDo);
            Assert.AreEqual(3, shranjen.NajdaljseTrajanjeUr);
            Assert.IsTrue(shranjen.Aktiven);
        }

        // ---------- Urejanje (US-21) ----------

        [TestMethod]
        public async Task Test_PosodobiAsync_ShraniSpremembe()
        {
            using var baza = new TestnaBaza();
            var prostor = Dodaj(baza, "Stara dvorana", "marko");
            var podatki = Podatki("Prenovljena dvorana");
            podatki.Opis = " Nov parket ";
            podatki.SlikaUrl = "https://primer.si/slika.jpg";
            podatki.Aktiven = false;

            var rezultat = await Service(baza).PosodobiAsync(prostor.Id, podatki, Marko);

            Assert.AreEqual(IzidProstora.Uspeh, rezultat.Izid);
            Assert.AreEqual("Spremembe prostora »Prenovljena dvorana« so shranjene.", rezultat.Sporocilo);
            var shranjen = baza.Kontekst.SportniProstori.Single();
            Assert.AreEqual("Prenovljena dvorana", shranjen.Naziv);
            Assert.AreEqual("Nov parket", shranjen.Opis);
            Assert.AreEqual("https://primer.si/slika.jpg", shranjen.SlikaUrl);
            Assert.IsFalse(shranjen.Aktiven);
            Assert.AreEqual("marko", shranjen.UpravljalecId);
        }

        [TestMethod]
        public async Task Test_PosodobiAsync_TujProstor_BrezSprememb()
        {
            using var baza = new TestnaBaza();
            var prostor = Dodaj(baza, "Tuja dvorana", "janez");

            var rezultat = await Service(baza).PosodobiAsync(prostor.Id, Podatki("Ukradena"), Marko);

            Assert.AreEqual(IzidProstora.Prepovedano, rezultat.Izid);
            Assert.AreEqual("Tuja dvorana", baza.Kontekst.SportniProstori.Single().Naziv);
        }

        // ---------- Brisanje (US-21) ----------

        [TestMethod]
        public async Task Test_IzbrisiAsync_NeobstojecProstor()
        {
            using var baza = new TestnaBaza();

            Assert.AreEqual(IzidProstora.NiNajden, (await Service(baza).IzbrisiAsync(5, Marko)).Izid);
        }

        [TestMethod]
        public async Task Test_IzbrisiAsync_ProstorSPrihajajocoRezervacijo_Konflikt()
        {
            using var baza = new TestnaBaza();
            var prostor = Dodaj(baza, "Zasedena dvorana", "marko");
            DodajRezervacijo(baza, prostor, 2, StatusRezervacije.NeObdelana);

            var rezultat = await Service(baza).IzbrisiAsync(prostor.Id, Marko);

            Assert.AreEqual(IzidProstora.Konflikt, rezultat.Izid);
            StringAssert.Contains(rezultat.Sporocilo, "ima prihajajoče rezervacije");
            Assert.AreEqual(1, baza.Kontekst.SportniProstori.Count());
        }

        [TestMethod]
        public async Task Test_IzbrisiAsync_SamoPretekleInPreklicaneRezervacije_Izbrise()
        {
            using var baza = new TestnaBaza();
            var prostor = Dodaj(baza, "Stara dvorana", "marko");
            DodajRezervacijo(baza, prostor, -2, StatusRezervacije.Potrjena);
            DodajRezervacijo(baza, prostor, 3, StatusRezervacije.Preklicana);

            var rezultat = await Service(baza).IzbrisiAsync(prostor.Id, Admin);

            Assert.AreEqual(IzidProstora.Uspeh, rezultat.Izid);
            Assert.AreEqual("Prostor »Stara dvorana« je izbrisan.", rezultat.Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.SportniProstori.Count());
        }

        // ---------- ProstorPodatki ----------

        private static List<ValidationResult> Preveri(ProstorPodatki podatki)
        {
            var napake = new List<ValidationResult>();
            Validator.TryValidateObject(podatki, new ValidationContext(podatki), napake, validateAllProperties: true);
            return napake;
        }

        [TestMethod]
        public void Test_ProstorPodatki_VeljavniPodatki_BrezNapak()
        {
            Assert.IsEmpty(Preveri(Podatki()));
        }

        [TestMethod]
        public void Test_ProstorPodatki_ManjkajociPodatki_SlovenskeNapake()
        {
            var napake = Preveri(new ProstorPodatki { Kapaciteta = 0 }).Select(n => n.ErrorMessage).ToList();

            CollectionAssert.IsSubsetOf(
                new[] { "Naziv je obvezen.", "Naslov je obvezen.", "Mesto je obvezno.", "Vrsta prostora je obvezna.",
                        "Kapaciteta mora biti med 1 in 10000 oseb." },
                napake);
        }

        [TestMethod]
        public void Test_ProstorPodatki_NeznanaVrsta()
        {
            var podatki = Podatki();
            podatki.Tip = (TipProstora)99;

            Assert.AreEqual("Neznana vrsta prostora.", Preveri(podatki).Single().ErrorMessage);
        }

        [TestMethod]
        [DataRow(16, 16)]
        [DataRow(18, 9)]
        public void Test_ProstorPodatki_KonecPredZacetkom(int od, int @do)
        {
            var podatki = Podatki();
            podatki.DelovniCasOd = new TimeOnly(od, 0);
            podatki.DelovniCasDo = new TimeOnly(@do, 0);

            var napaka = Preveri(podatki).Single();

            Assert.AreEqual("Konec delovnega časa mora biti po začetku.", napaka.ErrorMessage);
            CollectionAssert.AreEqual(new[] { nameof(ProstorPodatki.DelovniCasDo) }, napaka.MemberNames.ToArray());
        }

        [TestMethod]
        public void Test_ProstorPodatki_IzProstora()
        {
            var prostor = new SportniProstor
            {
                Naziv = "Telovadnica",
                Opis = "Opis",
                Naslov = "Ulica 1",
                Mesto = "Maribor",
                Tip = TipProstora.Fitnes,
                Kapaciteta = 20,
                CenaNaUro = 15m,
                DelovniCasOd = new TimeOnly(7, 0),
                DelovniCasDo = new TimeOnly(20, 0),
                NajdaljseTrajanjeUr = 4,
                SlikaUrl = "https://primer.si/a.png",
                Aktiven = false
            };

            var podatki = ProstorPodatki.Iz(prostor);
            var kopija = new SportniProstor();
            podatki.Prenesi(kopija);

            Assert.AreEqual(TipProstora.Fitnes, podatki.Tip);
            Assert.AreEqual(prostor.Naziv, kopija.Naziv);
            Assert.AreEqual(prostor.Opis, kopija.Opis);
            Assert.AreEqual(prostor.Naslov, kopija.Naslov);
            Assert.AreEqual(prostor.Mesto, kopija.Mesto);
            Assert.AreEqual(prostor.Kapaciteta, kopija.Kapaciteta);
            Assert.AreEqual(prostor.CenaNaUro, kopija.CenaNaUro);
            Assert.AreEqual(prostor.DelovniCasOd, kopija.DelovniCasOd);
            Assert.AreEqual(prostor.DelovniCasDo, kopija.DelovniCasDo);
            Assert.AreEqual(prostor.NajdaljseTrajanjeUr, kopija.NajdaljseTrajanjeUr);
            Assert.AreEqual(prostor.SlikaUrl, kopija.SlikaUrl);
            Assert.IsFalse(kopija.Aktiven);
        }

        [TestMethod]
        public void Test_ProstorDto_IzProstora()
        {
            var prostor = new SportniProstor
            {
                Id = 7,
                Naziv = "Bazen Ljudski vrt",
                Naslov = "Koroška 1",
                Mesto = "Maribor",
                Tip = TipProstora.SportnaDvorana,
                Kapaciteta = 50,
                CenaNaUro = 60m
            };

            var dto = ProstorDto.Iz(prostor);

            Assert.AreEqual(7, dto.Id);
            Assert.AreEqual("Bazen Ljudski vrt", dto.Naziv);
            Assert.AreEqual(TipProstora.SportnaDvorana, dto.Tip);
            Assert.AreEqual("Športna dvorana", dto.TipOpis);
            Assert.AreEqual(60m, dto.CenaNaUro);
            Assert.IsTrue(dto.Aktiven);
        }
    }
}
