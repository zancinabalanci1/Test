using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Test.Controllers;
using Test.Controllers.Api;
using Test.Data;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    // Nadomestek servisa za blokade za teste kontrolerjev.
    internal sealed class LazneBlokade : IBlokadeTerminovService
    {
        public BlokadeProstora Seznam { get; set; } =
            new(IzidBlokade.Uspeh, new SportniProstor { Id = 5, Naziv = "Lent" }, []);
        public RezultatBlokade Rezultat { get; set; } =
            new(IzidBlokade.Uspeh, "Termin je blokiran.", new BlokadaTermina { Id = 3, SportniProstorId = 5, Razlog = "Turnir" });
        public (int ProstorId, BlokadaPodatki Podatki, Izvajalec Kdo)? PrejetoDodajanje { get; private set; }
        public (int ProstorId, int BlokadaId, Izvajalec Kdo)? PrejetoOdstranjevanje { get; private set; }

        public Task<BlokadeProstora> ZaUpravljalcaAsync(int prostorId, Izvajalec kdo) => Task.FromResult(Seznam);

        public Task<RezultatBlokade> DodajAsync(int prostorId, BlokadaPodatki podatki, Izvajalec kdo)
        {
            PrejetoDodajanje = (prostorId, podatki, kdo);
            return Task.FromResult(Rezultat);
        }

        public Task<RezultatBlokade> OdstraniAsync(int prostorId, int blokadaId, Izvajalec kdo)
        {
            PrejetoOdstranjevanje = (prostorId, blokadaId, kdo);
            return Task.FromResult(Rezultat);
        }
    }

    // Blokiranje terminov (US-26): servis, vpliv na rezervacije, kontrolerja.
    [TestClass]
    public sealed class BlokadeTerminovTests
    {
        // Torek, 15. 12. 2026 ob 20:00.
        private static readonly DateTime Zdaj = new(2026, 12, 15, 20, 0, 0);
        private static readonly DateTime Jutri = Zdaj.Date.AddDays(1);
        private static readonly Izvajalec Marko = new("marko", false);
        private static readonly Izvajalec Luka = new("luka", false);
        private static readonly Izvajalec Admin = new("admin", true);

        private static BlokadeTerminovService Service(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        private static SportniProstor Prostor(TestnaBaza baza, string naziv = "Lent", string upravljalec = "marko")
        {
            var prostor = baza.Dodaj(naziv);
            prostor.UpravljalecId = upravljalec;
            baza.Kontekst.SaveChanges();
            return prostor;
        }

        private static BlokadaPodatki Podatki(DateTime od, DateTime doo, string razlog = "Vzdrževanje") =>
            new() { Zacetek = od, Konec = doo, Razlog = razlog };

        private static BlokadaTermina Blokada(TestnaBaza baza, SportniProstor prostor, DateTime od, DateTime doo, string razlog = "Turnir")
        {
            var blokada = new BlokadaTermina
            {
                SportniProstorId = prostor.Id,
                Zacetek = od,
                Konec = doo,
                Razlog = razlog,
                UstvarilId = "marko"
            };
            baza.Kontekst.BlokadeTerminov.Add(blokada);
            baza.Kontekst.SaveChanges();
            return blokada;
        }

        private static void Rezervacija(TestnaBaza baza, SportniProstor prostor, DateTime od, int ure, StatusRezervacije status)
        {
            baza.Kontekst.Rezervacije.Add(new Rezervacija
            {
                SportniProstorId = prostor.Id,
                UporabnikId = "ana",
                Zacetek = od,
                Konec = od.AddHours(ure),
                Status = status
            });
            baza.Kontekst.SaveChanges();
        }

        // ---------- Servis: seznam ----------

        [TestMethod]
        public async Task Test_Seznam_SamoPrihajajoceUrejene()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(14), Jutri.AddHours(16), "Pozneje");
            Blokada(baza, lent, Jutri.AddHours(8), Jutri.AddHours(10), "Prej");
            Blokada(baza, lent, Zdaj.AddHours(-3), Zdaj.AddHours(-1), "Pretekla");
            Blokada(baza, lent, Zdaj.AddHours(-1), Zdaj.AddHours(1), "Trenutna");

            var rezultat = await Service(baza).ZaUpravljalcaAsync(lent.Id, Marko);

            Assert.AreEqual(IzidBlokade.Uspeh, rezultat.Izid);
            Assert.AreEqual("Lent", rezultat.Prostor!.Naziv);
            CollectionAssert.AreEqual(new[] { "Trenutna", "Prej", "Pozneje" }, rezultat.Blokade.Select(b => b.Razlog).ToArray());
        }

        [TestMethod]
        public async Task Test_Seznam_TujInNeobstojecProstor()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            var service = Service(baza);

            var tuj = await service.ZaUpravljalcaAsync(lent.Id, Luka);
            var neobstojec = await service.ZaUpravljalcaAsync(999, Marko);
            var admin = await service.ZaUpravljalcaAsync(lent.Id, Admin);

            Assert.AreEqual(IzidBlokade.Prepovedano, tuj.Izid);
            Assert.IsNull(tuj.Prostor);
            Assert.IsEmpty(tuj.Blokade);
            Assert.AreEqual(IzidBlokade.NiNajdena, neobstojec.Izid);
            Assert.AreEqual(IzidBlokade.Uspeh, admin.Izid);
        }

        // ---------- Servis: dodajanje ----------

        [TestMethod]
        public async Task Test_Dodaj_Uspesno()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            var rezultat = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(8), Jutri.AddHours(12), "  Vzdrževanje parketa "), Marko);

            Assert.AreEqual(IzidBlokade.Uspeh, rezultat.Izid);
            Assert.AreEqual("Termin 16. 12. 2026 08:00 – 12:00 v prostoru »Lent« je blokiran.", rezultat.Sporocilo);
            var shranjena = baza.Kontekst.BlokadeTerminov.Single();
            Assert.AreEqual("Vzdrževanje parketa", shranjena.Razlog);
            Assert.AreEqual("marko", shranjena.UstvarilId);
            Assert.AreEqual(Zdaj, shranjena.Ustvarjeno);
            Assert.AreEqual(lent.Id, shranjena.SportniProstorId);
        }

        [TestMethod]
        public async Task Test_Dodaj_AdministratorZaTujProstor()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            var rezultat = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(8), Jutri.AddHours(9)), Admin);

            Assert.AreEqual(IzidBlokade.Uspeh, rezultat.Izid);
        }

        [TestMethod]
        public async Task Test_Dodaj_TujInNeobstojecProstor()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            var service = Service(baza);
            var podatki = Podatki(Jutri.AddHours(8), Jutri.AddHours(9));

            var tuj = await service.DodajAsync(lent.Id, podatki, Luka);
            var neobstojec = await service.DodajAsync(999, podatki, Marko);

            Assert.AreEqual(IzidBlokade.Prepovedano, tuj.Izid);
            Assert.AreEqual("Ta prostor upravlja drug upravljalec.", tuj.Sporocilo);
            Assert.AreEqual(IzidBlokade.NiNajdena, neobstojec.Izid);
            Assert.AreEqual("Prostor ali blokada ne obstaja.", neobstojec.Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.BlokadeTerminov.Count());
        }

        [TestMethod]
        [DataRow(8, 0, 8, 0, "Konec blokade mora biti za začetkom.")]
        [DataRow(10, 0, 9, 0, "Konec blokade mora biti za začetkom.")]
        [DataRow(8, 30, 10, 0, "Blokada se mora začeti in končati ob polni uri.")]
        [DataRow(8, 0, 9, 15, "Blokada se mora začeti in končati ob polni uri.")]
        [DataRow(-6, 0, 9, 0, "Začetek blokade je v preteklosti. Blokirate lahko samo prihodnje termine.")]
        [DataRow(8, 0, 24 * 32, 0, "Blokada lahko traja največ 31 dni.")]
        public async Task Test_Dodaj_NeveljavenCas(int odUre, int odMinut, int doUre, int doMinut, string napaka)
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            var rezultat = await Service(baza).DodajAsync(lent.Id,
                Podatki(Jutri.AddHours(odUre).AddMinutes(odMinut), Jutri.AddHours(doUre).AddMinutes(doMinut)), Marko);

            Assert.AreEqual(IzidBlokade.Neveljavno, rezultat.Izid);
            Assert.AreEqual(napaka, rezultat.Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.BlokadeTerminov.Count());
        }

        [TestMethod]
        public async Task Test_Dodaj_SekundeNisoPolnaUra()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            var sekunde = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(8).AddSeconds(5), Jutri.AddHours(9)), Marko);
            var milisekunde = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(8), Jutri.AddHours(9).AddMilliseconds(5)), Marko);

            Assert.AreEqual(IzidBlokade.Neveljavno, sekunde.Izid);
            Assert.AreEqual(IzidBlokade.Neveljavno, milisekunde.Izid);
        }

        [TestMethod]
        public async Task Test_Dodaj_NajdaljsaDovoljena()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);

            var rezultat = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri, Jutri.AddDays(31)), Marko);

            Assert.AreEqual(IzidBlokade.Uspeh, rezultat.Izid);
            Assert.AreEqual("Termin 16. 12. 2026 00:00 – 16. 1. 2027 00:00 v prostoru »Lent« je blokiran.", rezultat.Sporocilo);
        }

        [TestMethod]
        public async Task Test_Dodaj_KonfliktZAktivnoRezervacijo()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            var tezno = Prostor(baza, "Tezno");
            Rezervacija(baza, lent, Jutri.AddHours(10), 2, StatusRezervacije.Potrjena);
            Rezervacija(baza, lent, Jutri.AddHours(13), 1, StatusRezervacije.NeObdelana);
            // Ne štejejo: preklicana, zavrnjena, drug prostor, izven časa.
            Rezervacija(baza, lent, Jutri.AddHours(9), 1, StatusRezervacije.Preklicana);
            Rezervacija(baza, lent, Jutri.AddHours(9), 1, StatusRezervacije.Zavrnjena);
            Rezervacija(baza, tezno, Jutri.AddHours(10), 1, StatusRezervacije.Potrjena);
            Rezervacija(baza, lent, Jutri.AddHours(16), 1, StatusRezervacije.Potrjena);

            var konflikt = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(9), Jutri.AddHours(16)), Marko);
            var prosto = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(8), Jutri.AddHours(10)), Marko);

            Assert.AreEqual(IzidBlokade.Konflikt, konflikt.Izid);
            Assert.AreEqual("V izbranem času ima prostor aktivne rezervacije (2). Najprej jih zavrnite ali izberite drug čas.", konflikt.Sporocilo);
            Assert.AreEqual(IzidBlokade.Uspeh, prosto.Izid);
        }

        [TestMethod]
        public async Task Test_Dodaj_KonfliktZObstojecoBlokado()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(10), Jutri.AddHours(12));

            var konflikt = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(11), Jutri.AddHours(13)), Marko);
            var takoj = await Service(baza).DodajAsync(lent.Id, Podatki(Jutri.AddHours(12), Jutri.AddHours(13)), Marko);

            Assert.AreEqual(IzidBlokade.Konflikt, konflikt.Izid);
            Assert.AreEqual("Izbrani čas se prekriva z obstoječo blokado (16. 12. 2026 10:00 – 12:00).", konflikt.Sporocilo);
            Assert.AreEqual(IzidBlokade.Uspeh, takoj.Izid);
        }

        [TestMethod]
        public async Task Test_Dodaj_BrezPodatkov()
        {
            using var baza = new TestnaBaza();

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Service(baza).DodajAsync(1, null!, Marko));
        }

        // ---------- Servis: odstranjevanje ----------

        [TestMethod]
        public async Task Test_Odstrani_Uspesno()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            var blokada = Blokada(baza, lent, Jutri.AddHours(8), Jutri.AddHours(10));
            baza.Kontekst.ChangeTracker.Clear();

            var rezultat = await Service(baza).OdstraniAsync(lent.Id, blokada.Id, Marko);

            Assert.AreEqual(IzidBlokade.Uspeh, rezultat.Izid);
            Assert.AreEqual("Blokada 16. 12. 2026 08:00 – 10:00 v prostoru »Lent« je odstranjena. Termini so spet prosti.", rezultat.Sporocilo);
            Assert.AreEqual(0, baza.Kontekst.BlokadeTerminov.Count());
        }

        [TestMethod]
        public async Task Test_Odstrani_Neuspesno()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            var tezno = Prostor(baza, "Tezno");
            var blokada = Blokada(baza, lent, Jutri.AddHours(8), Jutri.AddHours(10));
            var service = Service(baza);

            Assert.AreEqual(IzidBlokade.Prepovedano, (await service.OdstraniAsync(lent.Id, blokada.Id, Luka)).Izid);
            Assert.AreEqual(IzidBlokade.NiNajdena, (await service.OdstraniAsync(999, blokada.Id, Marko)).Izid);
            // Blokada drugega prostora in neobstoječa blokada.
            Assert.AreEqual(IzidBlokade.NiNajdena, (await service.OdstraniAsync(tezno.Id, blokada.Id, Marko)).Izid);
            Assert.AreEqual(IzidBlokade.NiNajdena, (await service.OdstraniAsync(lent.Id, 999, Marko)).Izid);
            Assert.AreEqual(1, baza.Kontekst.BlokadeTerminov.Count());
        }

        [TestMethod]
        public void Test_Sporocilo()
        {
            Assert.AreEqual("Prostor ali blokada ne obstaja.", BlokadeTerminovService.Sporocilo(IzidBlokade.NiNajdena));
            Assert.AreEqual("Ta prostor upravlja drug upravljalec.", BlokadeTerminovService.Sporocilo(IzidBlokade.Prepovedano));
        }

        [TestMethod]
        public async Task Test_BlokadeSeIzbrisejoSProstorom()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(8), Jutri.AddHours(10));

            baza.Kontekst.SportniProstori.Remove(lent);
            await baza.Kontekst.SaveChangesAsync();

            Assert.AreEqual(0, baza.Kontekst.BlokadeTerminov.Count());
        }

        // ---------- Vpliv na rezervacije ----------

        private static RezervacijaService Rezervacije(TestnaBaza baza) => new(baza.Kontekst, new FiksniCas(Zdaj));

        [TestMethod]
        public async Task Test_Koledar_PrikazeBlokiraneTermine()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(9), Jutri.AddHours(11), "Turnir");
            Blokada(baza, lent, Zdaj.Date.AddHours(8), Zdaj.Date.AddHours(22), "Danes zaprto");
            Rezervacija(baza, lent, Jutri.AddHours(12), 1, StatusRezervacije.Potrjena);

            var koledar = await Rezervacije(baza).PridobiKoledarAsync(lent.Id, DateOnly.FromDateTime(Zdaj), 2);
            var danes = koledar!.Dnevi[0].Termini;
            var jutri = koledar.Dnevi[1].Termini;

            // Pretekli del blokade ostane »pretekel«, prihodnji je blokiran z razlogom.
            Assert.AreEqual(StanjeTermina.Pretekel, danes.Single(t => t.Zacetek.Hour == 19).Stanje);
            Assert.AreEqual(StanjeTermina.Blokiran, danes.Single(t => t.Zacetek.Hour == 21).Stanje);
            Assert.AreEqual(StanjeTermina.Prost, jutri.Single(t => t.Zacetek.Hour == 8).Stanje);
            var blokiran = jutri.Single(t => t.Zacetek.Hour == 10);
            Assert.AreEqual(StanjeTermina.Blokiran, blokiran.Stanje);
            Assert.AreEqual("Turnir", blokiran.Razlog);
            Assert.IsFalse(blokiran.JeProst);
            Assert.AreEqual(StanjeTermina.Prost, jutri.Single(t => t.Zacetek.Hour == 11).Stanje);
            Assert.AreEqual(StanjeTermina.Zaseden, jutri.Single(t => t.Zacetek.Hour == 12).Stanje);
            Assert.IsNull(jutri.Single(t => t.Zacetek.Hour == 12).Razlog);
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijo_BlokiranZacetek()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(9), Jutri.AddHours(11), "Turnir");

            var model = await Rezervacije(baza).PripraviRezervacijoAsync(lent.Id, Jutri.AddHours(10));

            Assert.IsEmpty(model!.MoznaTrajanja);
            Assert.AreEqual("Izbrani termin je zaprt za rezervacije (razlog: Turnir). Izberite drug termin.", model.Napaka);
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijo_BlokadaOmejiTrajanje()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(9), Jutri.AddHours(11));
            // Blokada pred izbranim začetkom ne vpliva.
            Blokada(baza, lent, Jutri.AddHours(6), Jutri.AddHours(8));

            var model = await Rezervacije(baza).PripraviRezervacijoAsync(lent.Id, Jutri.AddHours(8));

            CollectionAssert.AreEqual(new[] { 1 }, model!.MoznaTrajanja.ToArray());
            Assert.IsNull(model.Napaka);
        }

        [TestMethod]
        public async Task Test_PripraviRezervacijo_ZasedenoBrezBlokade()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(11), Jutri.AddHours(12));
            Rezervacija(baza, lent, Jutri.AddHours(10), 1, StatusRezervacije.Potrjena);

            var model = await Rezervacije(baza).PripraviRezervacijoAsync(lent.Id, Jutri.AddHours(10));

            Assert.AreEqual(RezervacijaService.ZasedenTermin, model!.Napaka);
        }

        [TestMethod]
        public async Task Test_Ustvari_BlokiranTerminZavrnjen()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(9), Jutri.AddHours(10), "Čiščenje");

            var delno = await Rezervacije(baza).UstvariAsync(lent.Id, Jutri.AddHours(8), "ana", 2);
            var pred = await Rezervacije(baza).UstvariAsync(lent.Id, Jutri.AddHours(8), "ana", 1);

            Assert.IsFalse(delno.Uspeh);
            Assert.AreEqual("Izbrani termin je zaprt za rezervacije (razlog: Čiščenje). Izberite drug termin.", delno.Napaka);
            Assert.IsTrue(pred.Uspeh);
            Assert.AreEqual(1, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        public async Task Test_Iskanje_IzlociBlokiraneProstore()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Prostor(baza, "Tezno");
            Blokada(baza, lent, Jutri.AddHours(10), Jutri.AddHours(12));
            var service = new ProstorService(baza.Kontekst, new FiksniCas(Zdaj));
            var jutri = DateOnly.FromDateTime(Jutri);

            var ob10 = await service.IsciAsync(new IskanjeProstorov { ProstDne = jutri, ProstOb = 10 });
            var ob13 = await service.IsciAsync(new IskanjeProstorov { ProstDne = jutri, ProstOb = 13 });

            CollectionAssert.AreEqual(new[] { "Tezno" }, ob10.Select(p => p.Naziv).ToArray());
            Assert.HasCount(2, ob13);
        }

        [TestMethod]
        public async Task Test_Razpolozljivost_PreskociBlokado()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            // Danes je zaprto do konca dneva, jutri do 10:00.
            Blokada(baza, lent, Zdaj, Jutri.AddHours(10));

            var razpolozljivost = await new ProstorService(baza.Kontekst, new FiksniCas(Zdaj)).PridobiRazpolozljivostAsync(lent);

            Assert.AreEqual(0, razpolozljivost.ProstihDanes);
            Assert.AreEqual(Jutri.AddHours(10), razpolozljivost.PrviProstTermin);
        }

        [TestMethod]
        public async Task Test_DemoPodatki_DodajoBlokado()
        {
            using var baza = new TestnaBaza();
            ZacetniPodatki.Napolni(baza.Kontekst);
            var prvi = baza.Kontekst.SportniProstori.OrderBy(p => p.Id).First();

            await DemoPodatki.NapolniAsync(baza.Kontekst, TestnaIdentiteta.UserManager(baza), TestnaIdentiteta.RoleManager(baza), new FiksniCas(Zdaj));

            var blokada = baza.Kontekst.BlokadeTerminov.Single();
            Assert.AreEqual(prvi.Id, blokada.SportniProstorId);
            Assert.AreEqual(Zdaj.Date.AddDays(3).Add(prvi.DelovniCasOd.ToTimeSpan()), blokada.Zacetek);
            Assert.AreEqual(blokada.Zacetek.AddHours(2), blokada.Konec);
            Assert.AreEqual("Vzdrževanje parketa", blokada.Razlog);
            Assert.AreEqual(baza.Kontekst.SportniProstori.Find(prvi.Id)!.UpravljalecId, blokada.UstvarilId);
            Assert.IsFalse(baza.Kontekst.Rezervacije.Any(r => r.SportniProstorId == prvi.Id && r.Zacetek < blokada.Konec && r.Konec > blokada.Zacetek));
        }

        // ---------- Modeli ----------

        [TestMethod]
        public void Test_BlokadaPodatki_Validacija()
        {
            static List<ValidationResult> Napake(BlokadaPodatki p)
            {
                var napake = new List<ValidationResult>();
                Validator.TryValidateObject(p, new ValidationContext(p), napake, validateAllProperties: true);
                return napake;
            }

            Assert.IsEmpty(Napake(Podatki(Jutri.AddHours(8), Jutri.AddHours(9))));
            var obrnjena = Napake(Podatki(Jutri.AddHours(9), Jutri.AddHours(9)));
            Assert.AreEqual("Konec blokade mora biti za začetkom.", obrnjena.Single().ErrorMessage);
            Assert.AreEqual(nameof(BlokadaPodatki.Konec), obrnjena.Single().MemberNames.Single());

            Assert.AreEqual("Konec blokade je obvezen.",
                Napake(new BlokadaPodatki { Zacetek = Jutri, Razlog = "Turnir" }).Single().ErrorMessage);

            // Validate neposredno: brez začetka ali konca ne javi napake (to naredi [Required]).
            Assert.IsEmpty(new BlokadaPodatki { Konec = Jutri }.Validate(new ValidationContext(new object())));
            Assert.IsEmpty(new BlokadaPodatki { Zacetek = Jutri }.Validate(new ValidationContext(new object())));

            var prazna = Napake(new BlokadaPodatki());
            CollectionAssert.AreEquivalent(
                new[] { "Začetek blokade je obvezen.", "Konec blokade je obvezen.", "Razlog blokade je obvezen." },
                prazna.Select(n => n.ErrorMessage).ToArray());
            Assert.AreEqual("Razlog je lahko dolg največ 200 znakov.",
                Napake(Podatki(Jutri.AddHours(8), Jutri.AddHours(9), new string('x', 201))).Single().ErrorMessage);
        }

        [TestMethod]
        public void Test_BlokadaDto()
        {
            var dto = BlokadaDto.Iz(new BlokadaTermina { Id = 3, SportniProstorId = 5, Zacetek = Jutri, Konec = Jutri.AddHours(1), Razlog = "Turnir" });

            Assert.AreEqual(new BlokadaDto(3, 5, Jutri, Jutri.AddHours(1), "Turnir"), dto);
        }

        // ---------- Kontroler za upravljalca ----------

        private static BlokadeTerminovController Kontroler(LazneBlokade blokade)
        {
            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
            };
            return new BlokadeTerminovController(blokade)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new PrazenTempDataProvider())
            };
        }

        [TestMethod]
        public void Test_Kontrolerja_SamoUpravljalecInAdministrator()
        {
            Assert.AreEqual("Upravljalec,Administrator", typeof(BlokadeTerminovController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
            Assert.AreEqual("Upravljalec,Administrator", typeof(BlokadeApiController).GetCustomAttribute<AuthorizeAttribute>()?.Roles);
        }

        [TestMethod]
        public async Task Test_Kontroler_Index()
        {
            var kontroler = Kontroler(new LazneBlokade());

            var view = await kontroler.Index(5) as ViewResult;

            Assert.AreEqual("Index", view!.ViewName);
            var model = (BlokadeProstoraViewModel)view.Model!;
            Assert.AreEqual("Lent", model.Prostor.Naziv);
            Assert.IsNull(model.Nova.Zacetek);
        }

        [TestMethod]
        public async Task Test_Kontroler_IndexNeuspesno()
        {
            var blokade = new LazneBlokade { Seznam = new(IzidBlokade.NiNajdena, null, []) };
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(blokade).Index(5));

            blokade.Seznam = new(IzidBlokade.Prepovedano, null, []);
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(blokade).Index(5));
        }

        [TestMethod]
        public async Task Test_Kontroler_DodajUspesno()
        {
            var blokade = new LazneBlokade();
            var kontroler = Kontroler(blokade);
            var podatki = Podatki(Jutri.AddHours(8), Jutri.AddHours(9));

            var preusmeritev = await kontroler.Dodaj(5, podatki) as RedirectToActionResult;

            Assert.AreEqual("Index", preusmeritev!.ActionName);
            Assert.AreEqual(5, preusmeritev.RouteValues!["id"]);
            Assert.AreEqual("Termin je blokiran.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual((5, podatki, new Izvajalec("marko", false)), blokade.PrejetoDodajanje!.Value);
        }

        [TestMethod]
        public async Task Test_Kontroler_DodajNeveljavenObrazec()
        {
            var blokade = new LazneBlokade();
            var kontroler = Kontroler(blokade);
            kontroler.ModelState.AddModelError("Nova.Razlog", "Razlog blokade je obvezen.");
            var podatki = new BlokadaPodatki();

            var view = await kontroler.Dodaj(5, podatki) as ViewResult;

            Assert.AreSame(podatki, ((BlokadeProstoraViewModel)view!.Model!).Nova);
            Assert.IsNull(blokade.PrejetoDodajanje);
        }

        [TestMethod]
        [DataRow(IzidBlokade.Neveljavno)]
        [DataRow(IzidBlokade.Konflikt)]
        public async Task Test_Kontroler_DodajZavrnjeno(IzidBlokade izid)
        {
            var blokade = new LazneBlokade { Rezultat = new(izid, "Napaka blokade.") };
            var kontroler = Kontroler(blokade);

            var view = await kontroler.Dodaj(5, Podatki(Jutri.AddHours(8), Jutri.AddHours(9))) as ViewResult;

            Assert.AreEqual("Index", view!.ViewName);
            Assert.AreEqual("Napaka blokade.", kontroler.ModelState[string.Empty]!.Errors.Single().ErrorMessage);
        }

        [TestMethod]
        public async Task Test_Kontroler_DodajTujAliNeobstojec()
        {
            var blokade = new LazneBlokade { Rezultat = new(IzidBlokade.NiNajdena) };
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(blokade).Dodaj(5, Podatki(Jutri, Jutri.AddHours(1))));

            blokade.Rezultat = new(IzidBlokade.Prepovedano);
            Assert.IsInstanceOfType<ForbidResult>(await Kontroler(blokade).Dodaj(5, Podatki(Jutri, Jutri.AddHours(1))));
        }

        [TestMethod]
        public async Task Test_Kontroler_Odstrani()
        {
            var blokade = new LazneBlokade { Rezultat = new(IzidBlokade.Uspeh, "Blokada je odstranjena.") };
            var kontroler = Kontroler(blokade);

            var preusmeritev = await kontroler.Odstrani(5, 3) as RedirectToActionResult;

            Assert.AreEqual("Index", preusmeritev!.ActionName);
            Assert.AreEqual("Blokada je odstranjena.", kontroler.TempData[RacunController.KljucSporocila]);
            Assert.AreEqual((5, 3, new Izvajalec("marko", false)), blokade.PrejetoOdstranjevanje!.Value);

            blokade.Rezultat = new(IzidBlokade.NiNajdena);
            Assert.IsInstanceOfType<NotFoundResult>(await Kontroler(blokade).Odstrani(5, 3));
        }

        // ---------- REST API ----------

        private static BlokadeApiController Api(LazneBlokade blokade) => new(blokade)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "marko")], "Test"))
                }
            }
        };

        private static void PreveriNapako(IActionResult? rezultat, int status, string? naslov)
        {
            var objekt = (ObjectResult)rezultat!;
            Assert.AreEqual(status, objekt.StatusCode);
            Assert.AreEqual(naslov, ((ProblemDetails)objekt.Value!).Title);
        }

        [TestMethod]
        public async Task Test_Api_Seznam()
        {
            var blokade = new LazneBlokade();
            blokade.Seznam = blokade.Seznam with { Blokade = [new BlokadaTermina { Id = 3, SportniProstorId = 5, Razlog = "Turnir" }] };

            var ok = (await Api(blokade).Seznam(5)).Result as OkObjectResult;

            Assert.AreEqual("Turnir", ((IReadOnlyList<BlokadaDto>)ok!.Value!).Single().Razlog);
        }

        [TestMethod]
        [DataRow(IzidBlokade.NiNajdena, 404, "Prostor ali blokada ne obstaja.")]
        [DataRow(IzidBlokade.Prepovedano, 403, "Ta prostor upravlja drug upravljalec.")]
        public async Task Test_Api_SeznamNeuspesno(IzidBlokade izid, int status, string naslov)
        {
            var blokade = new LazneBlokade { Seznam = new(izid, null, []) };

            PreveriNapako((await Api(blokade).Seznam(5)).Result, status, naslov);
        }

        [TestMethod]
        public async Task Test_Api_Dodaj()
        {
            var blokade = new LazneBlokade();
            var podatki = Podatki(Jutri.AddHours(8), Jutri.AddHours(9));

            var created = (await Api(blokade).Dodaj(5, podatki)).Result as CreatedResult;

            Assert.AreEqual("/api/prostori/5/blokade/3", created!.Location);
            Assert.AreEqual(3, ((BlokadaDto)created.Value!).Id);
            Assert.AreEqual((5, podatki, new Izvajalec("marko", false)), blokade.PrejetoDodajanje!.Value);
        }

        [TestMethod]
        [DataRow(IzidBlokade.Neveljavno, 400)]
        [DataRow(IzidBlokade.Konflikt, 409)]
        [DataRow(IzidBlokade.NiNajdena, 404)]
        [DataRow(IzidBlokade.Prepovedano, 403)]
        public async Task Test_Api_DodajNeuspesno(IzidBlokade izid, int status)
        {
            var blokade = new LazneBlokade { Rezultat = new(izid, "Napaka.") };

            PreveriNapako((await Api(blokade).Dodaj(5, Podatki(Jutri, Jutri.AddHours(1)))).Result, status, "Napaka.");
        }

        [TestMethod]
        public async Task Test_Api_Odstrani()
        {
            var blokade = new LazneBlokade();

            Assert.IsInstanceOfType<NoContentResult>(await Api(blokade).Odstrani(5, 3));
            Assert.AreEqual((5, 3, new Izvajalec("marko", false)), blokade.PrejetoOdstranjevanje!.Value);

            blokade.Rezultat = new(IzidBlokade.NiNajdena, "Prostor ali blokada ne obstaja.");
            PreveriNapako(await Api(blokade).Odstrani(5, 3), 404, "Prostor ali blokada ne obstaja.");
        }

        [TestMethod]
        public async Task Test_ApiRezervacije_BlokiranTermin409()
        {
            using var baza = new TestnaBaza();
            var lent = Prostor(baza);
            Blokada(baza, lent, Jutri.AddHours(9), Jutri.AddHours(10), "Turnir");
            var api = new RezervacijeApiController(Rezervacije(baza), null!)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ana")], "Test"))
                    }
                }
            };

            var rezultat = await api.Ustvari(new NovaRezervacijaZahteva { ProstorId = lent.Id, Zacetek = Jutri.AddHours(9), TrajanjeUr = 1 });

            PreveriNapako(rezultat.Result, 409, "Izbrani termin je zaprt za rezervacije (razlog: Turnir). Izberite drug termin.");
        }
    }
}
