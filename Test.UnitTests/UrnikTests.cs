using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Delovni čas in cenik (US-22).
    [TestClass]
    public sealed class UrnikTests
    {
        // Torek, 15. 12. 2026 ob 20:00. 19. 12. je sobota, 20. 12. nedelja, 21. 12. ponedeljek.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Sobota = new(2026, 12, 19);
        private static readonly DateTime Nedelja = new(2026, 12, 20);
        private static readonly DateTime Ponedeljek = new(2026, 12, 21);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static TimeOnly Ura(int h) => new(h, 0);

        private static SportniProstor Prostor() => new()
        {
            Naziv = "Lent",
            CenaNaUro = 80m,
            DelovniCasOd = Ura(8),
            DelovniCasDo = Ura(22),
            DelovniDnevi =
            [
                new DelovniDan { Dan = DneviTedna.Nedelja, Zaprto = true },
                new DelovniDan { Dan = DneviTedna.Sobota, Od = Ura(9), Do = Ura(14) }
            ],
            Ceniki = [new CenovnoObdobje { Dnevi = DneviTedna.Vikend | DneviTedna.Petek, Od = Ura(10), Do = Ura(12), CenaNaUro = 100m }]
        };

        // ---------- Pravila urnika ----------

        [TestMethod]
        [DataRow(DayOfWeek.Monday, DneviTedna.Ponedeljek, "ponedeljek", "ob ponedeljkih")]
        [DataRow(DayOfWeek.Tuesday, DneviTedna.Torek, "torek", "ob torkih")]
        [DataRow(DayOfWeek.Wednesday, DneviTedna.Sreda, "sreda", "ob sredah")]
        [DataRow(DayOfWeek.Thursday, DneviTedna.Četrtek, "četrtek", "ob četrtkih")]
        [DataRow(DayOfWeek.Friday, DneviTedna.Petek, "petek", "ob petkih")]
        [DataRow(DayOfWeek.Saturday, DneviTedna.Sobota, "sobota", "ob sobotah")]
        [DataRow(DayOfWeek.Sunday, DneviTedna.Nedelja, "nedelja", "ob nedeljah")]
        public void Test_Dnevi(DayOfWeek dan, DneviTedna zastavica, string ime, string obDnevih)
        {
            Assert.AreEqual(zastavica, Urnik.Dan(dan));
            Assert.IsTrue(Urnik.JeEnDan(zastavica));
            Assert.AreEqual(ime, Urnik.Ime(zastavica));
            Assert.AreEqual(obDnevih, Urnik.ObDnevih(zastavica));
        }

        [TestMethod]
        public void Test_OpisiInIzbire()
        {
            Assert.AreEqual("vsak dan", Urnik.Opis(DneviTedna.VsiDnevi));
            Assert.AreEqual("pon–pet", Urnik.Opis(DneviTedna.Delavniki));
            Assert.AreEqual("sob–ned", Urnik.Opis(DneviTedna.Vikend));
            Assert.AreEqual("ponedeljek, sreda", Urnik.Opis(DneviTedna.Ponedeljek | DneviTedna.Sreda));
            Assert.IsFalse(Urnik.JeEnDan(DneviTedna.Vikend));
            Assert.HasCount(10, Urnik.IzbireDni);
            Assert.AreEqual("08:00 – 22:00", Urnik.Cas(Ura(8), Ura(22)));
        }

        [TestMethod]
        public void Test_DelovniCas()
        {
            var p = Prostor();

            Assert.AreEqual((true, Ura(8), Ura(22)), Urnik.DelovniCas(p, DayOfWeek.Monday));
            Assert.AreEqual((true, Ura(9), Ura(14)), Urnik.DelovniCas(p, DayOfWeek.Saturday));
            Assert.IsFalse(Urnik.DelovniCas(p, DneviTedna.Nedelja).Odprto);
        }

        [TestMethod]
        public void Test_CenaUre()
        {
            var p = Prostor();

            Assert.AreEqual(100m, Urnik.CenaUre(p, Sobota.AddHours(10)));
            Assert.AreEqual(100m, Urnik.CenaUre(p, Ponedeljek.AddDays(4).AddHours(11)));
            Assert.AreEqual(80m, Urnik.CenaUre(p, Sobota.AddHours(12)));
            Assert.AreEqual(80m, Urnik.CenaUre(p, Sobota.AddHours(9)));
            Assert.AreEqual(80m, Urnik.CenaUre(p, Ponedeljek.AddHours(10)));
        }

        [TestMethod]
        public void Test_CenikPoUrah()
        {
            var izracun = Cenik.Izracunaj(Prostor(), Sobota.AddHours(9), 3);

            CollectionAssert.AreEqual(new[] { 80m, 100m, 100m }, izracun.Postavke.Select(x => x.Cena).ToArray());
            Assert.AreEqual(280m, izracun.Skupaj);
            Assert.AreEqual(80m, izracun.CenaNaUro);
        }

        [TestMethod]
        public void Test_TerminiDneva()
        {
            var p = Prostor();

            Assert.IsEmpty(RezervacijaService.TerminiDneva(p, DateOnly.FromDateTime(Nedelja)).ToList());
            var sobota = RezervacijaService.TerminiDneva(p, DateOnly.FromDateTime(Sobota)).ToList();
            Assert.HasCount(5, sobota);
            Assert.AreEqual(Sobota.AddHours(9), sobota[0].Zacetek);
            Assert.HasCount(14, RezervacijaService.TerminiDneva(p, DateOnly.FromDateTime(Ponedeljek)).ToList());
        }

        // ---------- Rezervacije upoštevajo urnik ----------

        private static SportniProstor ShraniProstor(TestnaBaza baza, string upravljalec = "marko")
        {
            var p = Prostor();
            p.Mesto = "Maribor";
            p.Naslov = "Glavna 1";
            p.Kapaciteta = 20;
            p.UpravljalecId = upravljalec;
            baza.Kontekst.SportniProstori.Add(p);
            baza.Kontekst.SaveChanges();
            return p;
        }

        [TestMethod]
        public async Task Test_Rezervacija_UpostevaUrnik()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);
            baza.Kontekst.ChangeTracker.Clear();
            var service = new RezervacijaService(baza.Kontekst, new FiksniCas(Zdaj));

            var nedelja = await service.UstvariAsync(p.Id, Nedelja.AddHours(10), "ana");
            var sobotaZgodaj = await service.UstvariAsync(p.Id, Sobota.AddHours(8), "ana");
            var sobotaPredolgo = await service.UstvariAsync(p.Id, Sobota.AddHours(13), "ana", 2);
            var sobota = await service.UstvariAsync(p.Id, Sobota.AddHours(10), "ana", 2);

            Assert.AreEqual("Prostor je ob nedeljah zaprt. Izberite drug dan.", nedelja.Napaka);
            Assert.AreEqual("Termin mora biti v delovnem času prostora (09:00 – 14:00) in se začeti ob polni uri.", sobotaZgodaj.Napaka);
            Assert.AreEqual("Rezervacija se mora končati do zaprtja prostora (14:00).", sobotaPredolgo.Napaka);
            Assert.IsTrue(sobota.Uspeh);
            Assert.AreEqual(200m, sobota.Rezervacija!.Cena);

            var model = await service.PripraviRezervacijoAsync(p.Id, Sobota.AddHours(13));
            CollectionAssert.AreEqual(new[] { 1 }, model!.MoznaTrajanja.ToArray());

            var koledar = await service.PridobiKoledarAsync(p.Id, DateOnly.FromDateTime(Sobota), 3);
            Assert.IsEmpty(koledar!.Dnevi[1].Termini);
            Assert.AreEqual(Ura(8), koledar.Ure[0]);
            Assert.HasCount(14, koledar.Ure);
            Assert.IsNull(KoledarViewModel.TerminOb(koledar.Dnevi[0], Ura(8)));
            Assert.AreEqual(StanjeTermina.Zaseden, KoledarViewModel.TerminOb(koledar.Dnevi[0], Ura(10))!.Stanje);
        }

        // ---------- Modeli ----------

        private static List<ValidationResult> Napake(object model)
        {
            var napake = new List<ValidationResult>();
            Validator.TryValidateObject(model, new ValidationContext(model), napake, validateAllProperties: true);
            return napake;
        }

        [TestMethod]
        public void Test_DelovniDanPodatki_Validacija()
        {
            Assert.IsEmpty(Napake(new DelovniDanPodatki { Dan = DneviTedna.Nedelja, Zaprto = true }));
            Assert.IsEmpty(Napake(new DelovniDanPodatki { Dan = DneviTedna.Sobota, Od = Ura(9), Do = Ura(14) }));
            Assert.AreEqual("Izberite en dan v tednu.", Napake(new DelovniDanPodatki { Dan = DneviTedna.Vikend, Zaprto = true }).Single().ErrorMessage);
            const string brezUr = "Za odprt dan vnesite začetek in konec, konec mora biti po začetku.";
            Assert.AreEqual(brezUr, Napake(new DelovniDanPodatki { Dan = DneviTedna.Sobota }).Single().ErrorMessage);
            Assert.AreEqual(brezUr, Napake(new DelovniDanPodatki { Dan = DneviTedna.Sobota, Od = Ura(9) }).Single().ErrorMessage);
            Assert.AreEqual(brezUr, Napake(new DelovniDanPodatki { Dan = DneviTedna.Sobota, Od = Ura(9), Do = Ura(9) }).Single().ErrorMessage);
            Assert.AreEqual("Dan je obvezen.", Napake(new DelovniDanPodatki { Zaprto = true }).Single().ErrorMessage);

            // Validate neposredno: brez dneva ne javi napake (to naredi [Required]).
            Assert.IsEmpty(new DelovniDanPodatki { Zaprto = true }.Validate(new ValidationContext(new object())));
        }

        [TestMethod]
        public void Test_CenovnoObdobjePodatki_Validacija()
        {
            static CenovnoObdobjePodatki C(DneviTedna? d, int od, int doo, decimal cena = 50m) =>
                new() { Dnevi = d, Od = Ura(od), Do = Ura(doo), CenaNaUro = cena };

            Assert.IsEmpty(Napake(C(DneviTedna.Vikend, 18, 22)));
            Assert.AreEqual("Izberite vsaj en dan v tednu.", Napake(C(DneviTedna.Noben, 18, 22)).Single().ErrorMessage);
            Assert.AreEqual("Izberite vsaj en dan v tednu.", Napake(C((DneviTedna)128, 18, 22)).Single().ErrorMessage);
            Assert.AreEqual("Konec mora biti po začetku.", Napake(C(DneviTedna.Vikend, 18, 18)).Single().ErrorMessage);
            Assert.AreEqual("Cena mora biti med 0 in 1000 € na uro.", Napake(C(DneviTedna.Vikend, 18, 20, 5000m)).Single().ErrorMessage);
            // Validate neposredno: manjkajoči podatki so naloga [Required].
            Assert.IsEmpty(new CenovnoObdobjePodatki().Validate(new ValidationContext(new object())));
            Assert.IsEmpty(new CenovnoObdobjePodatki { Od = Ura(18) }.Validate(new ValidationContext(new object())));
            CollectionAssert.AreEquivalent(new[] { "Izberite dneve.", "Začetek je obvezen.", "Konec je obvezen." },
                Napake(new CenovnoObdobjePodatki()).Select(n => n.ErrorMessage).ToArray());
        }

        [TestMethod]
        public void Test_PretvorbeInDto()
        {
            var p = Prostor();
            p.Id = 7;

            var urnik = UrnikPodatki.Iz(p);
            Assert.HasCount(7, urnik.Dnevi);
            Assert.AreEqual(Ura(8), urnik.Dnevi[0].Od);
            Assert.IsTrue(urnik.Dnevi[6].Zaprto);

            var cena = CenovnoObdobjePodatki.Iz(p.Ceniki[0]);
            Assert.AreEqual(100m, cena.CenaNaUro);
            Assert.AreEqual(DneviTedna.Vikend | DneviTedna.Petek, cena.Dnevi);

            var dto = UrnikDto.Iz(p);
            Assert.AreEqual(7, dto.ProstorId);
            Assert.AreEqual(80m, dto.OsnovnaCenaNaUro);
            Assert.AreEqual(new DelovniDanDto(DneviTedna.Nedelja, "nedelja", true, null, null), dto.Urnik[6]);
            Assert.AreEqual(new DelovniDanDto(DneviTedna.Sobota, "sobota", false, Ura(9), Ura(14)), dto.Urnik[5]);
            Assert.AreEqual("petek, sobota, nedelja", dto.Cenik.Single().DneviOpis);
        }

        // ---------- Servis ----------

        private static UrnikService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static UrnikPodatki Teden(params DelovniDanPodatki[] dnevi) => new() { Dnevi = [.. dnevi] };

        [TestMethod]
        public async Task Test_JavniInPridobi()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);
            var zaprt = baza.Dodaj("Zaprt", aktiven: false);
            var service = Service(baza);

            Assert.AreEqual(2, (await service.JavniAsync(p.Id))!.DelovniDnevi.Count);
            Assert.IsNull(await service.JavniAsync(zaprt.Id));
            Assert.AreEqual(IzidUrnika.Uspeh, (await service.PridobiAsync(p.Id, Marko)).Izid);
            Assert.AreEqual(IzidUrnika.Uspeh, (await service.PridobiAsync(p.Id, Admin)).Izid);
            var tuj = await service.PridobiAsync(p.Id, Luka);
            Assert.AreEqual(IzidUrnika.Prepovedano, tuj.Izid);
            Assert.AreEqual("Ta prostor upravlja drug upravljalec.", tuj.Sporocilo);
            var ni = await service.PridobiAsync(999, Marko);
            Assert.AreEqual(IzidUrnika.NiNajden, ni.Izid);
            Assert.AreEqual("Prostor ne obstaja.", ni.Sporocilo);
        }

        [TestMethod]
        public async Task Test_ShraniUrnik()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);

            var rezultat = await Service(baza).ShraniUrnikAsync(p.Id, Teden(
                new DelovniDanPodatki { Dan = DneviTedna.Ponedeljek, Od = Ura(8), Do = Ura(22) },
                new DelovniDanPodatki { Dan = DneviTedna.Torek, Zaprto = true },
                new DelovniDanPodatki { Dan = DneviTedna.Sreda, Od = Ura(12), Do = Ura(20) }), Marko);

            Assert.AreEqual(IzidUrnika.Uspeh, rezultat.Izid);
            Assert.AreEqual("Urnik prostora »Lent« je shranjen.", rezultat.Sporocilo);
            baza.Kontekst.ChangeTracker.Clear();
            var shranjen = baza.Kontekst.SportniProstori.Single();
            // Ponedeljek je enak privzetemu, zato se ne shrani; prejšnji posebni dnevi so zamenjani.
            CollectionAssert.AreEquivalent(new[] { DneviTedna.Torek, DneviTedna.Sreda }, shranjen.DelovniDnevi.Select(d => d.Dan).ToArray());
            Assert.IsTrue(shranjen.DelovniDnevi.Single(d => d.Dan == DneviTedna.Torek).Zaprto);
        }

        [TestMethod]
        public async Task Test_ShraniUrnik_Napake()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);
            var service = Service(baza);

            var podvojen = await service.ShraniUrnikAsync(p.Id, Teden(
                new DelovniDanPodatki { Dan = DneviTedna.Torek, Zaprto = true },
                new DelovniDanPodatki { Dan = DneviTedna.Torek, Zaprto = true }), Marko);
            Assert.AreEqual(IzidUrnika.Neveljavno, podvojen.Izid);
            Assert.AreEqual("Vsak dan v tednu je lahko v urniku le enkrat.", podvojen.Sporocilo);

            Assert.AreEqual(IzidUrnika.Prepovedano, (await service.ShraniUrnikAsync(p.Id, Teden(), Luka)).Izid);
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.ShraniUrnikAsync(p.Id, null!, Marko));
        }

        [TestMethod]
        public async Task Test_ShraniUrnik_RezervacijeIzvenUrnika()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);
            void Rezervacija(DateTime od, StatusRezervacije status) =>
                baza.Kontekst.Rezervacije.Add(new Rezervacija { SportniProstorId = p.Id, UporabnikId = "ana", Zacetek = od, Konec = od.AddHours(2), Status = status });
            Rezervacija(Ponedeljek.AddHours(18), StatusRezervacije.Potrjena);
            Rezervacija(Ponedeljek.AddDays(7).AddHours(8), StatusRezervacije.NeObdelana);
            // Ne štejejo: preklicana in pretekla.
            Rezervacija(Ponedeljek.AddHours(8), StatusRezervacije.Preklicana);
            Rezervacija(Zdaj.AddDays(-1).AddHours(-12), StatusRezervacije.Potrjena);
            baza.Kontekst.SaveChanges();
            var service = Service(baza);

            var zaprto = await service.ShraniUrnikAsync(p.Id, Teden(new DelovniDanPodatki { Dan = DneviTedna.Ponedeljek, Zaprto = true }), Marko);
            var krajse = await service.ShraniUrnikAsync(p.Id, Teden(new DelovniDanPodatki { Dan = DneviTedna.Ponedeljek, Od = Ura(9), Do = Ura(22) }), Marko);
            var konecPrej = await service.ShraniUrnikAsync(p.Id, Teden(new DelovniDanPodatki { Dan = DneviTedna.Ponedeljek, Od = Ura(8), Do = Ura(19) }), Marko);
            var ustreza = await service.ShraniUrnikAsync(p.Id, Teden(new DelovniDanPodatki { Dan = DneviTedna.Ponedeljek, Od = Ura(8), Do = Ura(20) }), Marko);

            Assert.AreEqual(IzidUrnika.Konflikt, zaprto.Izid);
            StringAssert.StartsWith(zaprto.Sporocilo, "Novemu urniku ne ustreza 2 prihajajočih rezervacij (npr. #");
            StringAssert.Contains(zaprto.Sporocilo, "21. 12. 2026 18:00). Najprej jih zavrnite ali prilagodite urnik.");
            Assert.AreEqual(IzidUrnika.Konflikt, krajse.Izid);
            Assert.AreEqual(IzidUrnika.Konflikt, konecPrej.Izid);
            Assert.AreEqual(IzidUrnika.Uspeh, ustreza.Izid);
        }

        private static CenovnoObdobjePodatki Cena(DneviTedna dnevi, int od, int doo, decimal cena = 50m) =>
            new() { Dnevi = dnevi, Od = Ura(od), Do = Ura(doo), CenaNaUro = cena };

        [TestMethod]
        public async Task Test_Cenik_DodajPosodobiOdstrani()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);
            var service = Service(baza);

            var dodana = await service.DodajCenoAsync(p.Id, Cena(DneviTedna.Delavniki, 17, 22, 45.5m), Marko);
            Assert.AreEqual(IzidUrnika.Uspeh, dodana.Izid);
            Assert.AreEqual("Cena pon–pet 17:00 – 22:00: 45.5 €/uro je dodana v cenik.", dodana.Sporocilo);
            var id = dodana.Cena!.Id;

            // Sosednja ura in drugi dnevi se ne prekrivajo.
            Assert.AreEqual(IzidUrnika.Uspeh, (await service.DodajCenoAsync(p.Id, Cena(DneviTedna.Delavniki, 12, 17), Marko)).Izid);
            Assert.AreEqual(IzidUrnika.Uspeh, (await service.DodajCenoAsync(p.Id, Cena(DneviTedna.Sobota, 17, 22), Marko)).Izid);

            var prekrivanje = await service.DodajCenoAsync(p.Id, Cena(DneviTedna.Petek, 20, 23), Marko);
            Assert.AreEqual(IzidUrnika.Konflikt, prekrivanje.Izid);
            Assert.AreEqual("Cena se prekriva z obstoječo postavko cenika (pon–pet 17:00 – 22:00: 45.5 €/uro).", prekrivanje.Sporocilo);

            // Posodobitev se ne prekriva sama s sabo, lahko pa z drugo postavko.
            var posodobljena = await service.PosodobiCenoAsync(p.Id, id, Cena(DneviTedna.Delavniki, 18, 22, 60m), Marko);
            Assert.AreEqual(IzidUrnika.Uspeh, posodobljena.Izid);
            Assert.AreEqual("Cena pon–pet 18:00 – 22:00: 60 €/uro je posodobljena.", posodobljena.Sporocilo);
            Assert.AreEqual(IzidUrnika.Konflikt, (await service.PosodobiCenoAsync(p.Id, id, Cena(DneviTedna.Delavniki, 16, 22), Marko)).Izid);
            Assert.AreEqual(IzidUrnika.NiNajden, (await service.PosodobiCenoAsync(p.Id, 999, Cena(DneviTedna.Delavniki, 8, 9), Marko)).Izid);

            var odstranjena = await service.OdstraniCenoAsync(p.Id, id, Marko);
            Assert.AreEqual("Cena pon–pet 18:00 – 22:00: 60 €/uro je odstranjena iz cenika. Velja osnovna cena.", odstranjena.Sporocilo);
            var ni = await service.OdstraniCenoAsync(p.Id, id, Marko);
            Assert.AreEqual(IzidUrnika.NiNajden, ni.Izid);
            Assert.AreEqual(UrnikService.NeobstojecaCena, ni.Sporocilo);

            baza.Kontekst.ChangeTracker.Clear();
            Assert.HasCount(3, baza.Kontekst.SportniProstori.Single().Ceniki);
        }

        [TestMethod]
        public async Task Test_Cenik_TujProstorInBrezPodatkov()
        {
            using var baza = new TestnaBaza();
            var p = ShraniProstor(baza);
            var service = Service(baza);

            Assert.AreEqual(IzidUrnika.Prepovedano, (await service.DodajCenoAsync(p.Id, Cena(DneviTedna.Sobota, 8, 9), Luka)).Izid);
            Assert.AreEqual(IzidUrnika.Prepovedano, (await service.PosodobiCenoAsync(p.Id, 1, Cena(DneviTedna.Sobota, 8, 9), Luka)).Izid);
            Assert.AreEqual(IzidUrnika.NiNajden, (await service.OdstraniCenoAsync(999, 1, Marko)).Izid);
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.DodajCenoAsync(p.Id, null!, Marko));
            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PosodobiCenoAsync(p.Id, 1, null!, Marko));
        }

        // ---------- Kontrolerja ----------

        private sealed class LazniUrnik : IUrnikService
        {
            public static SportniProstor P => Prostor();

            public RezultatUrnika Pridobi { get; set; } = new(IzidUrnika.Uspeh, string.Empty, P);
            public RezultatUrnika Rezultat { get; set; } = new(IzidUrnika.Uspeh, "Shranjeno.", P, new CenovnoObdobje { Id = 3, Dnevi = DneviTedna.Vikend, CenaNaUro = 100m });
            public SportniProstor? Javni { get; set; } = P;
            public string? Klic { get; private set; }

            public Task<SportniProstor?> JavniAsync(int prostorId) => Task.FromResult(Javni);

            public Task<RezultatUrnika> PridobiAsync(int prostorId, Izvajalec kdo) => Task.FromResult(Pridobi);

            public Task<RezultatUrnika> ShraniUrnikAsync(int prostorId, UrnikPodatki podatki, Izvajalec kdo) => Klici("urnik");

            public Task<RezultatUrnika> DodajCenoAsync(int prostorId, CenovnoObdobjePodatki podatki, Izvajalec kdo) => Klici("dodaj");

            public Task<RezultatUrnika> PosodobiCenoAsync(int prostorId, int cenaId, CenovnoObdobjePodatki podatki, Izvajalec kdo) => Klici("posodobi");

            public Task<RezultatUrnika> OdstraniCenoAsync(int prostorId, int cenaId, Izvajalec kdo) => Klici("odstrani");

            private Task<RezultatUrnika> Klici(string ime)
            {
                Klic = ime;
                return Task.FromResult(Rezultat);
            }
        }

        private static HttpContext Http() => new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
        };

        private static UrnikController Kontroler(LazniUrnik urnik)
        {
            var http = Http();
            return new UrnikController(urnik)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator", typeof(UrnikController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
            Assert.AreEqual("Upravljalec,Administrator", typeof(UrnikApiController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
            Assert.IsNotNull(typeof(UrnikApiController).GetMethod(nameof(UrnikApiController.Urnik))!.GetCustomAttribute<AllowAnonymousAttribute>());
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var view = (ViewResult)await Kontroler(new LazniUrnik()).Index(5);
            var model = (UrnikViewModel)view.Model!;

            Assert.AreEqual("Index", view.ViewName);
            Assert.HasCount(7, model.Urnik.Dnevi);
            Assert.AreEqual(DneviTedna.Vikend, model.NovaCena.Dnevi);

            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(new LazniUrnik { Pridobi = new(IzidUrnika.NiNajden, "Ni.") }).Index(5));
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(new LazniUrnik { Pridobi = new(IzidUrnika.Prepovedano, "Tuj.") }).Index(5));
        }

        [TestMethod]
        public async Task Test_Kontroler_Shrani()
        {
            var urnik = new LazniUrnik();
            var kontroler = Kontroler(urnik);

            var preusmeritev = (RedirectToActionResult)await kontroler.Shrani(5, Teden());
            Assert.AreEqual("Index", preusmeritev.ActionName);
            Assert.AreEqual("Shranjeno.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual("urnik", urnik.Klic);

            urnik.Rezultat = new(IzidUrnika.Konflikt, "Rezervacije izven urnika.");
            var konflikt = Kontroler(urnik);
            var podatki = Teden(new DelovniDanPodatki { Dan = DneviTedna.Nedelja, Zaprto = true });
            var view = (ViewResult)await konflikt.Shrani(5, podatki);
            Assert.AreSame(podatki, ((UrnikViewModel)view.Model!).Urnik);
            Assert.AreEqual("Rezervacije izven urnika.", konflikt.ModelState[string.Empty]!.Errors.Single().ErrorMessage);

            urnik.Rezultat = new(IzidUrnika.NiNajden, "Ni.");
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(urnik).Shrani(5, Teden()));

            var neveljaven = Kontroler(new LazniUrnik());
            neveljaven.ModelState.AddModelError("Urnik.Dnevi[0].Do", "Napaka.");
            Assert.IsInstanceOfType<ViewResult>(await neveljaven.Shrani(5, Teden()));
        }

        [TestMethod]
        public async Task Test_Kontroler_DodajCeno()
        {
            var urnik = new LazniUrnik();
            Assert.IsInstanceOfType<RedirectToActionResult>(await Kontroler(urnik).DodajCeno(5, Cena(DneviTedna.Vikend, 18, 22)));

            urnik.Rezultat = new(IzidUrnika.Neveljavno, "Neveljavno.");
            var cena = Cena(DneviTedna.Vikend, 18, 22);
            var view = (ViewResult)await Kontroler(urnik).DodajCeno(5, cena);
            Assert.AreSame(cena, ((UrnikViewModel)view.Model!).NovaCena);

            var neveljaven = Kontroler(new LazniUrnik());
            neveljaven.ModelState.AddModelError("NovaCena.Do", "Konec mora biti po začetku.");
            Assert.AreSame(cena, ((UrnikViewModel)((ViewResult)await neveljaven.DodajCeno(5, cena)).Model!).NovaCena);
        }

        [TestMethod]
        public async Task Test_Kontroler_UrediInOdstraniCeno()
        {
            var urnik = new LazniUrnik();
            var kontroler = Kontroler(urnik);
            Assert.IsInstanceOfType<RedirectToActionResult>(await kontroler.UrediCeno(5, 3, Cena(DneviTedna.Vikend, 18, 22)));
            Assert.AreEqual("Shranjeno.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual("posodobi", urnik.Klic);

            var neveljaven = Kontroler(urnik);
            neveljaven.ModelState.AddModelError("Do", "Konec mora biti po začetku.");
            neveljaven.ModelState.AddModelError("CenaNaUro", "Cena mora biti med 0 in 1000 € na uro.");
            Assert.IsInstanceOfType<RedirectToActionResult>(await neveljaven.UrediCeno(5, 3, Cena(DneviTedna.Vikend, 18, 22)));
            Assert.AreEqual("Konec mora biti po začetku. Cena mora biti med 0 in 1000 € na uro.", neveljaven.TempData[UporabnikiController.KljucNapake]);

            urnik.Rezultat = new(IzidUrnika.Konflikt, "Prekrivanje.");
            var konflikt = Kontroler(urnik);
            Assert.IsInstanceOfType<RedirectToActionResult>(await konflikt.UrediCeno(5, 3, Cena(DneviTedna.Vikend, 18, 22)));
            Assert.AreEqual("Prekrivanje.", konflikt.TempData[UporabnikiController.KljucNapake]);

            urnik.Rezultat = new(IzidUrnika.Uspeh, "Odstranjeno.");
            var odstrani = Kontroler(urnik);
            Assert.IsInstanceOfType<RedirectToActionResult>(await odstrani.OdstraniCeno(5, 3));
            Assert.AreEqual("odstrani", urnik.Klic);

            urnik.Rezultat = new(IzidUrnika.Prepovedano, "Tuj.");
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(urnik).OdstraniCeno(5, 3));
        }

        // ---------- REST API ----------

        private static UrnikApiController Api(LazniUrnik urnik) => new(urnik)
        {
            ControllerContext = new ControllerContext { HttpContext = Http() }
        };

        private static void PreveriNapako(IActionResult? rezultat, int status, string naslov)
        {
            var objekt = (ObjectResult)rezultat!;
            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual(naslov, ((ProblemDetails)objekt.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_Urnik()
        {
            var urnik = new LazniUrnik();
            var ok = (OkObjectResult)(await Api(urnik).Urnik(5)).Result!;
            Assert.HasCount(7, ((UrnikDto)ok.Value!).Urnik);

            urnik.Javni = null;
            PreveriNapako((await Api(urnik).Urnik(5)).Result, 404, "Prostor ne obstaja.");
        }

        [TestMethod]
        public async Task Test_Api_ShraniUrnik()
        {
            var urnik = new LazniUrnik();
            Assert.IsInstanceOfType<OkObjectResult>((await Api(urnik).ShraniUrnik(5, Teden())).Result);

            urnik.Rezultat = new(IzidUrnika.Konflikt, "Konflikt.");
            PreveriNapako((await Api(urnik).ShraniUrnik(5, Teden())).Result, 409, "Konflikt.");
        }

        [TestMethod]
        [DataRow(IzidUrnika.NiNajden, 404)]
        [DataRow(IzidUrnika.Prepovedano, 403)]
        [DataRow(IzidUrnika.Konflikt, 409)]
        [DataRow(IzidUrnika.Neveljavno, 400)]
        public async Task Test_Api_CenikNapake(IzidUrnika izid, int status)
        {
            var urnik = new LazniUrnik { Rezultat = new(izid, "Napaka.") };

            PreveriNapako((await Api(urnik).DodajCeno(5, Cena(DneviTedna.Vikend, 18, 22))).Result, status, "Napaka.");
            PreveriNapako((await Api(urnik).PosodobiCeno(5, 3, Cena(DneviTedna.Vikend, 18, 22))).Result, status, "Napaka.");
            PreveriNapako(await Api(urnik).OdstraniCeno(5, 3), status, "Napaka.");
        }

        [TestMethod]
        public async Task Test_Api_CenikUspeh()
        {
            var urnik = new LazniUrnik();

            var created = (CreatedResult)(await Api(urnik).DodajCeno(5, Cena(DneviTedna.Vikend, 18, 22))).Result!;
            Assert.AreEqual("/api/prostori/5/cenik/3", created.Location);
            Assert.AreEqual("sob–ned", ((CenovnoObdobjeDto)created.Value!).DneviOpis);
            Assert.IsInstanceOfType<OkObjectResult>((await Api(urnik).PosodobiCeno(5, 3, Cena(DneviTedna.Vikend, 18, 22))).Result);
            Assert.IsInstanceOfType<NoContentResult>(await Api(urnik).OdstraniCeno(5, 3));
        }
    }
}
