using Microsoft.AspNetCore.Identity;
using Test.Models;
using Test.Services;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class UpravljanjeUporabnikovServiceTests
    {
        private const string Admin = "admin-id";

        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 0, 0);

        private static async Task<(UpravljanjeUporabnikovService Service, UserManager<ApplicationUser> Uporabniki)> Pripravi(
            TestnaBaza baza)
        {
            await TestnaIdentiteta.UstvariVlogeAsync(baza);
            var uporabniki = TestnaIdentiteta.UserManager(baza);
            return (new UpravljanjeUporabnikovService(uporabniki, baza.Kontekst, new FiksniCas(Zdaj)), uporabniki);
        }

        private static async Task<ApplicationUser> Ustvari(
            UserManager<ApplicationUser> uporabniki,
            string email,
            string ime,
            string priimek,
            string? vloga = Vloge.Uporabnik,
            bool aktiven = true)
        {
            var uporabnik = new ApplicationUser { UserName = email, Email = email, Ime = ime, Priimek = priimek, Aktiven = aktiven };
            Assert.IsTrue((await uporabniki.CreateAsync(uporabnik, "Geslo1234")).Succeeded);
            if (vloga is not null)
            {
                await uporabniki.AddToRoleAsync(uporabnik, vloga);
            }

            return uporabnik;
        }

        /// <summary>
        /// Uporabnik z neveljavnim e-poštnim naslovom, vpisan mimo UserManagerja –
        /// vsaka njegova posodobitev pade na preverjanju, tako preizkusimo pot z napako.
        /// </summary>
        private static ApplicationUser NeveljavenUporabnik(TestnaBaza baza, bool aktiven = true)
        {
            var uporabnik = new ApplicationUser
            {
                UserName = "neveljaven",
                NormalizedUserName = "NEVELJAVEN",
                Email = "ni-e-posta",
                NormalizedEmail = "NI-E-POSTA",
                Ime = "Napačen",
                Priimek = "Naslov",
                Aktiven = aktiven
            };
            baza.Kontekst.Users.Add(uporabnik);
            baza.Kontekst.SaveChanges();
            return uporabnik;
        }

        private static async Task<UpravljanjeUporabnikovService> PripraviStiri(TestnaBaza baza)
        {
            var (service, uporabniki) = await Pripravi(baza);
            await Ustvari(uporabniki, "dana@primer.si", "Dana", "Brez", vloga: null);
            await Ustvari(uporabniki, "cene@primer.si", "Cene", "Zupan", Vloge.Administrator, aktiven: false);
            await Ustvari(uporabniki, "bojan@drugo.si", "Bojan", "Kos", Vloge.Upravljalec);
            await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak");
            return service;
        }

        // ---------- Seznam in iskanje (US-39) ----------

        [TestMethod]
        public async Task Test_SeznamAsync_BrezFiltrov_VsiUrejeniInZGlavnoVlogo()
        {
            using var baza = new TestnaBaza();
            var service = await PripraviStiri(baza);

            var seznam = await service.SeznamAsync(null, null, null);

            CollectionAssert.AreEqual(
                new[] { "Ana Novak", "Bojan Kos", "Cene Zupan", "Dana Brez" },
                seznam.Select(u => u.PolnoIme).ToArray());
            CollectionAssert.AreEqual(
                new[] { Vloge.Uporabnik, Vloge.Upravljalec, Vloge.Administrator, UpravljanjeUporabnikovService.BrezVloge },
                seznam.Select(u => u.Vloga).ToArray());
            Assert.IsFalse(seznam.Single(u => u.Email == "cene@primer.si").Aktiven);
        }

        [TestMethod]
        [DataRow("novak", "Ana Novak")]
        [DataRow("  KOS ", "Bojan Kos")]
        [DataRow("@drugo.si", "Bojan Kos")]
        [DataRow("cene zupan", "Cene Zupan")]
        public async Task Test_SeznamAsync_Iskanje_PoImenuPriimkuInEposti(string iskanje, string pricakovan)
        {
            using var baza = new TestnaBaza();
            var service = await PripraviStiri(baza);

            var seznam = await service.SeznamAsync(iskanje, null, null);

            Assert.AreEqual(pricakovan, seznam.Single().PolnoIme);
        }

        [TestMethod]
        public async Task Test_SeznamAsync_PraznoIskanje_VrneVse()
        {
            using var baza = new TestnaBaza();
            var service = await PripraviStiri(baza);

            Assert.HasCount(4, await service.SeznamAsync("   ", "", null));
        }

        [TestMethod]
        public async Task Test_SeznamAsync_IskanjeSSumniki()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            await Ustvari(uporabniki, "ziga@primer.si", "Žiga", "Šuštar");

            Assert.AreEqual("Žiga Šuštar", (await service.SeznamAsync("šušt", null, null)).Single().PolnoIme);
        }

        [TestMethod]
        public async Task Test_SeznamAsync_FiltraPoVlogiInStanju()
        {
            using var baza = new TestnaBaza();
            var service = await PripraviStiri(baza);

            Assert.AreEqual("Bojan Kos", (await service.SeznamAsync(null, Vloge.Upravljalec, null)).Single().PolnoIme);
            Assert.AreEqual("Cene Zupan", (await service.SeznamAsync(null, null, false)).Single().PolnoIme);
            Assert.HasCount(3, await service.SeznamAsync(null, null, true));
            Assert.IsEmpty(await service.SeznamAsync("ana", Vloge.Administrator, null));
        }

        // ---------- Podrobnosti (US-39) ----------

        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("ne-obstaja")]
        public async Task Test_PodrobnostiAsync_NeobstojecUporabnik_VrneNull(string? id)
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            Assert.IsNull(await service.PodrobnostiAsync(id));
        }

        [TestMethod]
        public async Task Test_PodrobnostiAsync_VrnePodatkeInStevilaRezervacij()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var ana = await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak", Vloge.Upravljalec);
            await uporabniki.SetPhoneNumberAsync(ana, "041 123 456");
            var prostor = baza.Dodaj("Telovadnica");

            Rezervacija Rezervacija(int cezDni, StatusRezervacije status) => new()
            {
                SportniProstorId = prostor.Id,
                UporabnikId = ana.Id,
                Zacetek = Zdaj.AddDays(cezDni),
                Konec = Zdaj.AddDays(cezDni).AddHours(1),
                Status = status
            };

            baza.Kontekst.Rezervacije.AddRange(
                Rezervacija(2, StatusRezervacije.Potrjena),
                Rezervacija(3, StatusRezervacije.Preklicana),
                Rezervacija(-2, StatusRezervacije.Potrjena));
            baza.Kontekst.SaveChanges();

            var podrobnosti = await service.PodrobnostiAsync(ana.Id);

            Assert.IsNotNull(podrobnosti);
            Assert.AreEqual(ana.Id, podrobnosti.Id);
            Assert.AreEqual("Ana Novak", podrobnosti.PolnoIme);
            Assert.AreEqual("AN", podrobnosti.Zacetnice);
            Assert.AreEqual("ana@primer.si", podrobnosti.Email);
            Assert.AreEqual("041 123 456", podrobnosti.Telefon);
            Assert.AreEqual(Vloge.Upravljalec, podrobnosti.Vloga);
            Assert.IsTrue(podrobnosti.Aktiven);
            Assert.AreEqual(ana.Ustvarjen, podrobnosti.Ustvarjen);
            Assert.AreEqual(3, podrobnosti.SteviloRezervacij);
            Assert.AreEqual(1, podrobnosti.PrihajajoceRezervacije);
            Assert.IsFalse(podrobnosti.JeTrenutniUporabnik);
        }

        // ---------- Vloge (US-03) ----------

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_NeznanaVloga_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var ana = await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak");

            var rezultat = await service.SpremeniVlogoAsync(ana.Id, "Superman", Admin);

            Assert.AreEqual(IzidUpravljanja.Zavrnjeno, rezultat.Izid);
            Assert.AreEqual("Izbrana vloga ne obstaja.", rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_NeobstojecUporabnik_NiNajden()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            var rezultat = await service.SpremeniVlogoAsync("ne-obstaja", Vloge.Upravljalec, Admin);

            Assert.AreSame(RezultatUpravljanja.Neobstojec, rezultat);
            Assert.AreEqual(IzidUpravljanja.NiNajden, rezultat.Izid);
        }

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_LastnaVloga_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var admin = await Ustvari(uporabniki, "admin@primer.si", "Admin", "Sistema", Vloge.Administrator);

            var rezultat = await service.SpremeniVlogoAsync(admin.Id, Vloge.Uporabnik, admin.Id);

            Assert.AreEqual(IzidUpravljanja.Zavrnjeno, rezultat.Izid);
            StringAssert.Contains(rezultat.Sporocilo, "Svoje vloge ne morete spremeniti");
            Assert.IsTrue(await uporabniki.IsInRoleAsync(admin, Vloge.Administrator));
        }

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_EnakaVloga_BrezSprememb()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var ana = await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak");

            var rezultat = await service.SpremeniVlogoAsync(ana.Id, Vloge.Uporabnik, Admin);

            Assert.AreEqual(IzidUpravljanja.Uspeh, rezultat.Izid);
            Assert.AreEqual("Ana Novak že ima vlogo »Uporabnik«.", rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_ZamenjaVlogo()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var ana = await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak");

            var rezultat = await service.SpremeniVlogoAsync(ana.Id, Vloge.Upravljalec, Admin);

            Assert.AreEqual(IzidUpravljanja.Uspeh, rezultat.Izid);
            Assert.AreEqual("Vloga uporabnika Ana Novak je spremenjena v »Upravljalec«.", rezultat.Sporocilo);
            CollectionAssert.AreEqual(new[] { Vloge.Upravljalec }, (await uporabniki.GetRolesAsync(ana)).ToArray());
        }

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_UporabnikBrezVloge_DobiVlogo()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var dana = await Ustvari(uporabniki, "dana@primer.si", "Dana", "Brez", vloga: null);

            var rezultat = await service.SpremeniVlogoAsync(dana.Id, Vloge.Administrator, Admin);

            Assert.AreEqual(IzidUpravljanja.Uspeh, rezultat.Izid);
            Assert.IsTrue(await uporabniki.IsInRoleAsync(dana, Vloge.Administrator));
        }

        [TestMethod]
        public async Task Test_SpremeniVlogoAsync_NapakaPriShranjevanju_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);
            var neveljaven = NeveljavenUporabnik(baza);

            var rezultat = await service.SpremeniVlogoAsync(neveljaven.Id, Vloge.Upravljalec, Admin);

            Assert.AreEqual(IzidUpravljanja.Zavrnjeno, rezultat.Izid);
            Assert.IsFalse(string.IsNullOrWhiteSpace(rezultat.Sporocilo));
        }

        // ---------- Aktivacija in deaktivacija (US-42) ----------

        [TestMethod]
        public async Task Test_NastaviAktivnostAsync_NeobstojecUporabnik_NiNajden()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            Assert.AreEqual(IzidUpravljanja.NiNajden, (await service.NastaviAktivnostAsync(null, false, Admin)).Izid);
        }

        [TestMethod]
        public async Task Test_NastaviAktivnostAsync_LastenRacun_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var admin = await Ustvari(uporabniki, "admin@primer.si", "Admin", "Sistema", Vloge.Administrator);

            var rezultat = await service.NastaviAktivnostAsync(admin.Id, false, admin.Id);

            Assert.AreEqual(IzidUpravljanja.Zavrnjeno, rezultat.Izid);
            Assert.AreEqual("Svojega računa ne morete deaktivirati.", rezultat.Sporocilo);
            Assert.IsTrue((await uporabniki.FindByIdAsync(admin.Id))!.Aktiven);
        }

        [TestMethod]
        [DataRow(true, "Račun uporabnika Ana Novak je že aktiven.")]
        [DataRow(false, "Račun uporabnika Ana Novak je že deaktiviran.")]
        public async Task Test_NastaviAktivnostAsync_StanjeZeNastavljeno(bool aktiven, string sporocilo)
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var ana = await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak", aktiven: aktiven);

            var rezultat = await service.NastaviAktivnostAsync(ana.Id, aktiven, Admin);

            Assert.AreEqual(IzidUpravljanja.Uspeh, rezultat.Izid);
            Assert.AreEqual(sporocilo, rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_NastaviAktivnostAsync_Deaktivacija_OdjaviInOhraniPodatke()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var ana = await Ustvari(uporabniki, "ana@primer.si", "Ana", "Novak");
            var prostor = baza.Dodaj("Telovadnica");
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = ana.Id,
                Zacetek = Zdaj.AddDays(1),
                Konec = Zdaj.AddDays(1).AddHours(1)
            });
            baza.Kontekst.SaveChanges();
            var stariZig = ana.SecurityStamp;

            var rezultat = await service.NastaviAktivnostAsync(ana.Id, false, Admin);

            Assert.AreEqual(IzidUpravljanja.Uspeh, rezultat.Izid);
            StringAssert.Contains(rezultat.Sporocilo, "je deaktiviran");
            var shranjena = (await uporabniki.FindByIdAsync(ana.Id))!;
            Assert.IsFalse(shranjena.Aktiven);
            Assert.AreNotEqual(stariZig, shranjena.SecurityStamp);
            Assert.AreEqual("Ana", shranjena.Ime);
            Assert.AreEqual(1, baza.Kontekst.Rezervacije.Count(r => r.UporabnikId == ana.Id));
        }

        [TestMethod]
        public async Task Test_NastaviAktivnostAsync_Aktivacija()
        {
            using var baza = new TestnaBaza();
            var (service, uporabniki) = await Pripravi(baza);
            var peter = await Ustvari(uporabniki, "peter@primer.si", "Peter", "Kos", aktiven: false);

            var rezultat = await service.NastaviAktivnostAsync(peter.Id, true, Admin);

            Assert.AreEqual(IzidUpravljanja.Uspeh, rezultat.Izid);
            Assert.AreEqual("Račun uporabnika Peter Kos je znova aktiven.", rezultat.Sporocilo);
            Assert.IsTrue((await uporabniki.FindByIdAsync(peter.Id))!.Aktiven);
        }

        [TestMethod]
        public async Task Test_NastaviAktivnostAsync_NapakaPriShranjevanju_Zavrnjeno()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);
            var neveljaven = NeveljavenUporabnik(baza);

            var rezultat = await service.NastaviAktivnostAsync(neveljaven.Id, false, Admin);

            Assert.AreEqual(IzidUpravljanja.Zavrnjeno, rezultat.Izid);
            Assert.IsFalse(string.IsNullOrWhiteSpace(rezultat.Sporocilo));
        }

        // ---------- Pomožno ----------

        [TestMethod]
        public void Test_RezultatUpravljanja_Tovarne()
        {
            Assert.AreEqual(new RezultatUpravljanja(IzidUpravljanja.Uspeh, "ok"), RezultatUpravljanja.Uspesno("ok"));
            Assert.AreEqual(new RezultatUpravljanja(IzidUpravljanja.Zavrnjeno, "ne"), RezultatUpravljanja.Zavrnjeno("ne"));
        }

        [TestMethod]
        [DataRow(Vloge.Administrator, "text-bg-danger")]
        [DataRow(Vloge.Upravljalec, "text-bg-warning")]
        [DataRow(Vloge.Uporabnik, "text-bg-primary")]
        [DataRow(UpravljanjeUporabnikovService.BrezVloge, "text-bg-light border")]
        public void Test_Vloge_BarvaZnacke(string vloga, string barva)
        {
            Assert.AreEqual(barva, Vloge.BarvaZnacke(vloga));
        }
    }
}
