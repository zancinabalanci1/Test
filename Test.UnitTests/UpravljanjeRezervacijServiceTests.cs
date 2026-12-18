using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class UpravljanjeRezervacijServiceTests
    {
        private static readonly DateTime Zdaj = new(2026, 12, 14, 10, 0, 0);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static UpravljanjeRezervacijService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, string naziv, string upravljalec, decimal cena = 20m)
        {
            var prostor = baza.Dodaj(naziv, cena: cena);
            prostor.UpravljalecId = upravljalec;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static Rezervacija Rezervacija(
            TestnaBaza baza, SportniProstor prostor, int cezDni, int ure = 1,
            StatusRezervacije status = StatusRezervacije.NeObdelana, string uporabnik = "ana")
        {
            var rezervacija = new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = uporabnik,
                Zacetek = Zdaj.AddDays(cezDni),
                Konec = Zdaj.AddDays(cezDni).AddHours(ure),
                Status = status,
                Cena = ure * prostor.CenaNaUro
            };
            baza.Kontekst.Rezervacije.Add(rezervacija);
            baza.Kontekst.SaveChanges();
            return rezervacija;
        }

        private static void DodajAno(TestnaBaza baza)
        {
            baza.Kontekst.Users.Add(new ApplicationUser
            {
                Id = "ana",
                UserName = "ana@primer.si",
                Email = "ana@primer.si",
                Ime = "Ana",
                Priimek = "Novak"
            });
            baza.Kontekst.SaveChanges();
        }

        // ---------- Pregled (US-24) ----------

        [TestMethod]
        public async Task Test_PrihajajoceAsync_CakajoceRezervacijeMojihProstorov()
        {
            using var baza = new TestnaBaza();
            DodajAno(baza);
            var moj = Prostor(baza, "Moja dvorana", "marko", cena: 30m);
            var tuj = Prostor(baza, "Tuja dvorana", "janez");
            var cakajoca = Rezervacija(baza, moj, 2, ure: 2);
            Rezervacija(baza, moj, 1, status: StatusRezervacije.Potrjena);
            Rezervacija(baza, moj, -1);
            Rezervacija(baza, tuj, 3);

            var seznam = await Service(baza).PrihajajoceAsync(Marko, samoCakajoce: true);

            var r = seznam.Single();
            Assert.AreEqual(cakajoca.Id, r.Id);
            Assert.AreEqual(moj.Id, r.ProstorId);
            Assert.AreEqual("Moja dvorana", r.Prostor);
            Assert.AreEqual("Ana Novak", r.Uporabnik);
            Assert.AreEqual("ana@primer.si", r.Email);
            Assert.AreEqual(Zdaj.AddDays(2), r.Zacetek);
            Assert.AreEqual(Zdaj.AddDays(2).AddHours(2), r.Konec);
            Assert.AreEqual(StatusRezervacije.NeObdelana, r.Status);
            Assert.AreEqual("Čaka na potrditev", r.StatusOpis);
            Assert.AreEqual(60m, r.Cena);
            Assert.IsNull(r.RazlogZavrnitve);
        }

        [TestMethod]
        public async Task Test_PrihajajoceAsync_VseInNeznanUporabnik()
        {
            using var baza = new TestnaBaza();
            var moj = Prostor(baza, "Moja dvorana", "marko");
            Rezervacija(baza, moj, 2, uporabnik: "izbrisan");
            Rezervacija(baza, moj, 1, status: StatusRezervacije.Potrjena, uporabnik: "izbrisan");

            var seznam = await Service(baza).PrihajajoceAsync(Marko, samoCakajoce: false);

            Assert.HasCount(2, seznam);
            Assert.AreEqual(StatusRezervacije.Potrjena, seznam[0].Status);
            Assert.AreEqual("Neznan uporabnik", seznam[0].Uporabnik);
            Assert.AreEqual(string.Empty, seznam[0].Email);
        }

        [TestMethod]
        public async Task Test_PrihajajoceAsync_AdministratorVidiVse()
        {
            using var baza = new TestnaBaza();
            Rezervacija(baza, Prostor(baza, "A", "marko"), 1);
            Rezervacija(baza, Prostor(baza, "B", "janez"), 2);

            Assert.HasCount(2, await Service(baza).PrihajajoceAsync(Admin, samoCakajoce: true));
        }

        // ---------- Potrditev ----------

        [TestMethod]
        public async Task Test_PotrdiAsync_NeobstojecaRezervacija()
        {
            using var baza = new TestnaBaza();

            var rezultat = await Service(baza).PotrdiAsync(42, Marko);

            Assert.AreEqual(new RezultatOdlocitve(IzidOdlocitve.NiNajdena, "Rezervacija ne obstaja."), rezultat);
        }

        [TestMethod]
        public async Task Test_PotrdiAsync_TujProstor_Prepovedano()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Tuja dvorana", "janez"), 2);

            var rezultat = await Service(baza).PotrdiAsync(r.Id, Marko);

            Assert.AreEqual(IzidOdlocitve.Prepovedano, rezultat.Izid);
            Assert.AreEqual(StatusRezervacije.NeObdelana, baza.Kontekst.Rezervacije.Single().Status);
        }

        [TestMethod]
        public async Task Test_PotrdiAsync_ZeOdlocena_Konflikt()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Dvorana", "marko"), 2, status: StatusRezervacije.Preklicana);

            var rezultat = await Service(baza).PotrdiAsync(r.Id, Marko);

            Assert.AreEqual(IzidOdlocitve.Konflikt, rezultat.Izid);
            Assert.AreEqual($"O rezervaciji #{r.Id} je že odločeno (status: Preklicana).", rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_PotrdiAsync_PreteklaRezervacija_Konflikt()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Dvorana", "marko"), -1);

            var rezultat = await Service(baza).PotrdiAsync(r.Id, Marko);

            Assert.AreEqual(IzidOdlocitve.Konflikt, rezultat.Izid);
            StringAssert.Contains(rezultat.Sporocilo, "Termin je že minil");
        }

        [TestMethod]
        public async Task Test_PotrdiAsync_Uspeh_UporabnikDobiObvestilo()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Dvorana Tabor", "marko"), 2);

            var rezultat = await Service(baza).PotrdiAsync(r.Id, Marko);

            Assert.AreEqual(IzidOdlocitve.Uspeh, rezultat.Izid);
            Assert.AreEqual(
                $"Rezervacija #{r.Id} (Dvorana Tabor, 16. 12. 2026 10:00) je potrjena. Uporabnik bo o tem obveščen.",
                rezultat.Sporocilo);
            var shranjena = baza.Kontekst.Rezervacije.Single();
            Assert.AreEqual(StatusRezervacije.Potrjena, shranjena.Status);
            Assert.AreEqual(Zdaj, shranjena.Obdelano);
            Assert.IsFalse(shranjena.ObvestiloPrebrano);
            Assert.IsNull(shranjena.RazlogZavrnitve);
        }

        // ---------- Zavrnitev ----------

        [TestMethod]
        public async Task Test_ZavrniAsync_PredolgRazlog_Neveljavno()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Dvorana", "marko"), 2);

            var rezultat = await Service(baza).ZavrniAsync(r.Id, new string('x', 301), Marko);

            Assert.AreEqual(IzidOdlocitve.Neveljavno, rezultat.Izid);
            Assert.AreEqual("Razlog zavrnitve je lahko dolg največ 300 znakov.", rezultat.Sporocilo);
            Assert.AreEqual(StatusRezervacije.NeObdelana, baza.Kontekst.Rezervacije.Single().Status);
        }

        [TestMethod]
        public async Task Test_ZavrniAsync_ZRazlogom()
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Dvorana", "marko"), 2);

            var rezultat = await Service(baza).ZavrniAsync(r.Id, "  Šolsko tekmovanje.  ", Marko);

            Assert.AreEqual(IzidOdlocitve.Uspeh, rezultat.Izid);
            StringAssert.Contains(rezultat.Sporocilo, "je zavrnjena");
            var shranjena = baza.Kontekst.Rezervacije.Single();
            Assert.AreEqual(StatusRezervacije.Zavrnjena, shranjena.Status);
            Assert.AreEqual("Šolsko tekmovanje.", shranjena.RazlogZavrnitve);
            Assert.IsFalse(shranjena.ObvestiloPrebrano);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("   ")]
        public async Task Test_ZavrniAsync_BrezRazloga_AdministratorLahkoOdloca(string? razlog)
        {
            using var baza = new TestnaBaza();
            var r = Rezervacija(baza, Prostor(baza, "Dvorana", "janez"), 2);

            var rezultat = await Service(baza).ZavrniAsync(r.Id, razlog, Admin);

            Assert.AreEqual(IzidOdlocitve.Uspeh, rezultat.Izid);
            Assert.IsNull(baza.Kontekst.Rezervacije.Single().RazlogZavrnitve);
        }

        [TestMethod]
        public async Task Test_ZavrniAsync_NeobstojecaRezervacija()
        {
            using var baza = new TestnaBaza();

            Assert.AreEqual(IzidOdlocitve.NiNajdena, (await Service(baza).ZavrniAsync(7, null, Marko)).Izid);
        }

        // ---------- Obvestila uporabniku (US-10) ----------

        [TestMethod]
        public async Task Test_MojeRezervacije_ObvestiloSePokazeEnkrat()
        {
            using var baza = new TestnaBaza();
            var prostor = Prostor(baza, "Dvorana", "marko");
            var potrjena = Rezervacija(baza, prostor, 2);
            var zavrnjena = Rezervacija(baza, prostor, 3);
            Rezervacija(baza, prostor, 4);
            var upravljanje = Service(baza);
            await upravljanje.PotrdiAsync(potrjena.Id, Marko);
            await upravljanje.ZavrniAsync(zavrnjena.Id, "Zaprto.", Marko);
            var rezervacije = new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj));

            var prvic = await rezervacije.PridobiMojeRezervacijeAsync("ana");
            var drugic = await rezervacije.PridobiMojeRezervacijeAsync("ana");

            CollectionAssert.AreEquivalent(new[] { potrjena.Id, zavrnjena.Id }, prvic.Obvestila.Select(r => r.Id).ToArray());
            Assert.AreEqual("Zaprto.", prvic.Obvestila.Single(r => r.Id == zavrnjena.Id).RazlogZavrnitve);
            Assert.IsEmpty(drugic.Obvestila);
        }

        [TestMethod]
        public void Test_RezervacijaDto_BrezProstora()
        {
            var dto = RezervacijaDto.Iz(new Rezervacija { Id = 3, Status = StatusRezervacije.Zavrnjena, RazlogZavrnitve = "Ne." });

            Assert.AreEqual(string.Empty, dto.Prostor);
            Assert.AreEqual("Zavrnjena", dto.StatusOpis);
            Assert.AreEqual("Ne.", dto.RazlogZavrnitve);
        }
    }
}
