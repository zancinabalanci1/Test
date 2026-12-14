using Test.Models;
using Test.Services;

namespace Test.UnitTests
{
    /// <summary>
    /// Obvestila in opomniki o rezervacijah (US-16): servis, besedila in nastanek obvestil ob dogodkih.
    /// </summary>
    [TestClass]
    public sealed class ObvestilaServiceTests
    {
        // Ponedeljek, 14. 12. 2026 ob 10:00.
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 0, 0);

        private static ObvestilaService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static Rezervacija Rezervacija(
            TestnaBaza baza, SportniProstor prostor, DateTime zacetek,
            StatusRezervacije status = StatusRezervacije.Potrjena, string uporabnik = "ana")
        {
            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = uporabnik,
                Zacetek = zacetek,
                Konec = zacetek.AddHours(2),
                Status = status
            };
            baza.Kontekst.Rezervacije.Add(rezervacija);
            baza.Kontekst.SaveChanges();
            return rezervacija;
        }

        private static Obvestilo Obvestilo(TestnaBaza baza, string uporabnik = "ana", bool prebrano = false, int minutPrej = 0)
        {
            var obvestilo = new Obvestilo
            {
                UporabnikId = uporabnik,
                Vrsta = VrstaObvestila.Oddana,
                Naslov = "Rezervacija oddana",
                Besedilo = "Besedilo",
                Ustvarjeno = Zdaj.AddMinutes(-minutPrej),
                Prebrano = prebrano
            };
            baza.Kontekst.Obvestila.Add(obvestilo);
            baza.Kontekst.SaveChanges();
            return obvestilo;
        }

        // ---------- Besedila in prikaz ----------

        [TestMethod]
        [DataRow(VrstaObvestila.Oddana, "Rezervacija oddana", "Vaša rezervacija #7 – Športna dvorana Lent, 15. 12. 2026, 18:00–20:00 čaka na potrditev upravljalca.")]
        [DataRow(VrstaObvestila.Potrjena, "Rezervacija potrjena", "Upravljalec je potrdil vašo rezervacijo #7 – Športna dvorana Lent, 15. 12. 2026, 18:00–20:00.")]
        [DataRow(VrstaObvestila.Zavrnjena, "Rezervacija zavrnjena", "Upravljalec je zavrnil vašo rezervacijo #7 – Športna dvorana Lent, 15. 12. 2026, 18:00–20:00.")]
        [DataRow(VrstaObvestila.Preklicana, "Rezervacija preklicana", "Preklicali ste rezervacijo #7 – Športna dvorana Lent, 15. 12. 2026, 18:00–20:00. Termin je spet prost.")]
        [DataRow(VrstaObvestila.Opomnik, "Opomnik na termin", "Jutri ob 18:00 imate rezervacijo #7 – Športna dvorana Lent, 15. 12. 2026, 18:00–20:00.")]
        public void Test_Ustvari_BesediloZaVsakoVrsto(VrstaObvestila vrsta, string naslov, string besedilo)
        {
            var rezervacija = new Rezervacija
            {
                Id = 7,
                UporabnikId = "ana",
                SportniProstor = new SportniProstor { Naziv = "Športna dvorana Lent" },
                Zacetek = new DateTime(2026, 12, 15, 18, 0, 0),
                Konec = new DateTime(2026, 12, 15, 20, 0, 0)
            };

            var obvestilo = ObvestilaBesedila.Ustvari(rezervacija, vrsta, Zdaj);

            Assert.AreEqual(naslov, obvestilo.Naslov);
            Assert.AreEqual(besedilo, obvestilo.Besedilo);
            Assert.AreEqual(vrsta, obvestilo.Vrsta);
            Assert.AreEqual("ana", obvestilo.UporabnikId);
            Assert.AreSame(rezervacija, obvestilo.Rezervacija);
            Assert.AreEqual(Zdaj, obvestilo.Ustvarjeno);
            Assert.IsFalse(obvestilo.Prebrano);
        }

        [TestMethod]
        public void Test_Ustvari_ZavrnitevZRazlogom_InOpomnikZaDanes()
        {
            var rezervacija = new Rezervacija
            {
                Id = 3,
                SportniProstor = new SportniProstor { Naziv = "Tabor" },
                Zacetek = Zdaj.AddHours(8),
                Konec = Zdaj.AddHours(9),
                RazlogZavrnitve = "Vzdrževanje dvorane."
            };

            StringAssert.EndsWith(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Zavrnjena, Zdaj).Besedilo,
                ". Razlog: Vzdrževanje dvorane.");
            StringAssert.StartsWith(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Opomnik, Zdaj).Besedilo,
                "Danes ob 18:00 imate rezervacijo #3 – Tabor, 14. 12. 2026, 18:00–19:00");
        }

        [TestMethod]
        [DataRow(VrstaObvestila.Oddana, "bi-send", "text-primary")]
        [DataRow(VrstaObvestila.Potrjena, "bi-check-circle", "text-success")]
        [DataRow(VrstaObvestila.Zavrnjena, "bi-x-circle", "text-danger")]
        [DataRow(VrstaObvestila.Preklicana, "bi-slash-circle", "text-secondary")]
        [DataRow(VrstaObvestila.Opomnik, "bi-alarm", "text-warning")]
        public void Test_IkonaInBarva(VrstaObvestila vrsta, string ikona, string barva)
        {
            Assert.AreEqual(ikona, vrsta.Ikona());
            Assert.AreEqual(barva, vrsta.Barva());
        }

        // ---------- Opomniki ----------

        [TestMethod]
        public async Task Test_UstvariOpomnikeAsync_PotrjeneDanesInJutri()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            var danes = Rezervacija(baza, lent, Zdaj.AddHours(8));
            var jutri = Rezervacija(baza, lent, Zdaj.Date.AddDays(1).AddHours(21));
            Rezervacija(baza, lent, Zdaj.Date.AddDays(2).AddHours(8));                          // pojutrišnjem
            Rezervacija(baza, lent, Zdaj.AddHours(-1));                                         // že začeta
            Rezervacija(baza, lent, Zdaj.AddHours(3), StatusRezervacije.NeObdelana);            // ni potrjena
            Rezervacija(baza, lent, Zdaj.AddHours(4), StatusRezervacije.Preklicana);            // preklicana
            Rezervacija(baza, lent, Zdaj.AddHours(5), uporabnik: "luka");                       // tuja

            Assert.AreEqual(2, await Service(baza).UstvariOpomnikeAsync("ana"));

            var opomniki = baza.Kontekst.Obvestila.OrderBy(o => o.RezervacijaId).ToList();
            CollectionAssert.AreEqual(new int?[] { danes.Id, jutri.Id }, opomniki.Select(o => o.RezervacijaId).ToList());
            Assert.IsTrue(opomniki.All(o => o.Vrsta == VrstaObvestila.Opomnik && o.UporabnikId == "ana" && !o.Prebrano));

            // Drugič se opomnik za isto rezervacijo ne ustvari več.
            Assert.AreEqual(0, await Service(baza).UstvariOpomnikeAsync("ana"));
            Assert.AreEqual(2, baza.Kontekst.Obvestila.Count());
        }

        // ---------- Seznam in štetje ----------

        [TestMethod]
        public async Task Test_PridobiAsync_NajprejNeprebranaInNajnovejsa_SamoMoja()
        {
            using var baza = new TestnaBaza();
            var staroPrebrano = Obvestilo(baza, prebrano: true, minutPrej: 1);
            var staroNeprebrano = Obvestilo(baza, minutPrej: 30);
            var novoNeprebrano = Obvestilo(baza, minutPrej: 5);
            Obvestilo(baza, uporabnik: "luka");
            Rezervacija(baza, baza.Dodaj("Lent"), Zdaj.AddHours(2));

            var obvestila = await Service(baza).PridobiAsync("ana");

            // Opomnik je nastal ob ogledu in je najnovejši.
            Assert.AreEqual(VrstaObvestila.Opomnik, obvestila[0].Vrsta);
            CollectionAssert.AreEqual(
                new[] { novoNeprebrano.Id, staroNeprebrano.Id, staroPrebrano.Id },
                obvestila.Skip(1).Select(o => o.Id).ToList());
        }

        [TestMethod]
        public async Task Test_PridobiAsync_NajvecPetdeset()
        {
            using var baza = new TestnaBaza();
            for (var i = 0; i <= ObvestilaService.NajvecObvestil; i++)
            {
                Obvestilo(baza, minutPrej: i);
            }

            Assert.HasCount(ObvestilaService.NajvecObvestil, await Service(baza).PridobiAsync("ana"));
        }

        [TestMethod]
        public async Task Test_SteviloNeprebranihAsync_VkljucnoZOpomniki()
        {
            using var baza = new TestnaBaza();
            Obvestilo(baza);
            Obvestilo(baza, prebrano: true);
            Obvestilo(baza, uporabnik: "luka");
            Rezervacija(baza, baza.Dodaj("Lent"), Zdaj.AddHours(2));

            Assert.AreEqual(2, await Service(baza).SteviloNeprebranihAsync("ana"));
            Assert.AreEqual(0, await Service(baza).SteviloNeprebranihAsync("maja"));
        }

        // ---------- Prebrano in brisanje ----------

        [TestMethod]
        public async Task Test_OznaciPrebranoAsync_SamoSvoje()
        {
            using var baza = new TestnaBaza();
            var moje = Obvestilo(baza);
            var tuje = Obvestilo(baza, uporabnik: "luka");

            Assert.IsTrue(await Service(baza).OznaciPrebranoAsync(moje.Id, "ana"));
            Assert.IsFalse(await Service(baza).OznaciPrebranoAsync(tuje.Id, "ana"));
            Assert.IsFalse(await Service(baza).OznaciPrebranoAsync(999, "ana"));

            baza.Kontekst.ChangeTracker.Clear();
            Assert.IsTrue(baza.Kontekst.Obvestila.Single(o => o.Id == moje.Id).Prebrano);
            Assert.IsFalse(baza.Kontekst.Obvestila.Single(o => o.Id == tuje.Id).Prebrano);
        }

        [TestMethod]
        public async Task Test_OznaciVsaPrebranaAsync_VrneSteviloInPustiTuja()
        {
            using var baza = new TestnaBaza();
            Obvestilo(baza);
            Obvestilo(baza);
            Obvestilo(baza, prebrano: true);
            Obvestilo(baza, uporabnik: "luka");

            Assert.AreEqual(2, await Service(baza).OznaciVsaPrebranaAsync("ana"));
            Assert.AreEqual(0, await Service(baza).OznaciVsaPrebranaAsync("ana"));
            Assert.AreEqual(1, baza.Kontekst.Obvestila.Count(o => !o.Prebrano));
        }

        [TestMethod]
        public async Task Test_IzbrisiAsync_SamoSvoje()
        {
            using var baza = new TestnaBaza();
            var moje = Obvestilo(baza);
            var tuje = Obvestilo(baza, uporabnik: "luka");

            Assert.IsTrue(await Service(baza).IzbrisiAsync(moje.Id, "ana"));
            Assert.IsFalse(await Service(baza).IzbrisiAsync(tuje.Id, "ana"));
            Assert.IsFalse(await Service(baza).IzbrisiAsync(moje.Id, "ana"));

            Assert.AreEqual(tuje.Id, baza.Kontekst.Obvestila.Single().Id);
        }

        [TestMethod]
        public void Test_IzbrisanaRezervacija_ObvestiloOstane()
        {
            using var baza = new TestnaBaza();
            var rezervacija = Rezervacija(baza, baza.Dodaj("Lent"), Zdaj.AddDays(3));
            baza.Kontekst.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Potrjena, Zdaj));
            baza.Kontekst.SaveChanges();

            baza.Kontekst.Rezervacije.Remove(rezervacija);
            baza.Kontekst.SaveChanges();
            baza.Kontekst.ChangeTracker.Clear();

            Assert.IsNull(baza.Kontekst.Obvestila.Single().RezervacijaId);
        }

        // ---------- Obvestila ob dogodkih ----------

        [TestMethod]
        public async Task Test_Oddaja_UstvariObvestilo()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");

            var rezultat = await new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj))
                .UstvariAsync(lent.Id, Zdaj.Date.AddDays(1).AddHours(10), "ana");

            var obvestilo = baza.Kontekst.Obvestila.Single();
            Assert.AreEqual(VrstaObvestila.Oddana, obvestilo.Vrsta);
            Assert.AreEqual(rezultat.Rezervacija!.Id, obvestilo.RezervacijaId);
            Assert.AreEqual("ana", obvestilo.UporabnikId);
            StringAssert.Contains(obvestilo.Besedilo, $"#{rezultat.Rezervacija.Id} – Lent");
        }

        [TestMethod]
        public async Task Test_Preklic_UstvariObvestilo()
        {
            using var baza = new TestnaBaza();
            var rezervacija = Rezervacija(baza, baza.Dodaj("Lent"), Zdaj.AddDays(3));

            await new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj)).PrekliciAsync(rezervacija.Id, "ana");

            var obvestilo = baza.Kontekst.Obvestila.Single();
            Assert.AreEqual(VrstaObvestila.Preklicana, obvestilo.Vrsta);
            Assert.AreEqual(rezervacija.Id, obvestilo.RezervacijaId);
        }

        [TestMethod]
        public async Task Test_PotrditevInZavrnitev_UstvariObvestili()
        {
            using var baza = new TestnaBaza();
            var lent = baza.Dodaj("Lent");
            lent.UpravljalecId = "marko";
            baza.Kontekst.SaveChanges();
            var prva = Rezervacija(baza, lent, Zdaj.AddDays(3), StatusRezervacije.NeObdelana);
            var druga = Rezervacija(baza, lent, Zdaj.AddDays(4), StatusRezervacije.NeObdelana);
            var upravljanje = new UpravljanjeRezervacijService(baza.Kontekst, new FiksniCas(Zdaj));

            await upravljanje.PotrdiAsync(prva.Id, new Izvajalec("marko", false));
            await upravljanje.ZavrniAsync(druga.Id, "Tekma.", new Izvajalec("marko", false));

            var obvestila = baza.Kontekst.Obvestila.OrderBy(o => o.Id).ToList();
            Assert.AreEqual((VrstaObvestila.Potrjena, (int?)prva.Id), (obvestila[0].Vrsta, obvestila[0].RezervacijaId));
            Assert.AreEqual((VrstaObvestila.Zavrnjena, (int?)druga.Id), (obvestila[1].Vrsta, obvestila[1].RezervacijaId));
            StringAssert.EndsWith(obvestila[1].Besedilo, "Razlog: Tekma.");
        }
    }
}
