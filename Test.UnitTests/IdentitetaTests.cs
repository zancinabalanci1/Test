using Microsoft.AspNetCore.Identity;
using Test.Data;
using Test.Models;
using Test.Services;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class IdentitetaTests
    {
        // ---------- SlovenskeNapakeIdentity ----------

        [TestMethod]
        public void Test_SlovenskeNapakeIdentity_VseNapakeSoVSlovenscini()
        {
            var opisi = new SlovenskeNapakeIdentity();

            var napake = new Dictionary<IdentityError, string>
            {
                [opisi.DefaultError()] = "Prišlo je do nepričakovane napake.",
                [opisi.DuplicateEmail("a@b.si")] = "Uporabnik z e-poštnim naslovom a@b.si že obstaja.",
                [opisi.DuplicateUserName("ana")] = "Uporabniško ime ana je že zasedeno.",
                [opisi.InvalidEmail("x")] = "E-poštni naslov x ni veljaven.",
                [opisi.InvalidUserName("x")] = "Uporabniško ime x ni veljavno.",
                [opisi.PasswordTooShort(8)] = "Geslo mora imeti vsaj 8 znakov.",
                [opisi.PasswordRequiresDigit()] = "Geslo mora vsebovati vsaj eno števko (0–9).",
                [opisi.PasswordRequiresLower()] = "Geslo mora vsebovati vsaj eno malo črko.",
                [opisi.PasswordRequiresUpper()] = "Geslo mora vsebovati vsaj eno veliko črko.",
                [opisi.PasswordRequiresNonAlphanumeric()] = "Geslo mora vsebovati vsaj en poseben znak.",
                [opisi.PasswordRequiresUniqueChars(3)] = "Geslo mora vsebovati vsaj 3 različnih znakov.",
                [opisi.PasswordMismatch()] = "Geslo ni pravilno.",
                [opisi.UserAlreadyInRole("Admin")] = "Uporabnik že ima vlogo Admin.",
                [opisi.UserNotInRole("Admin")] = "Uporabnik nima vloge Admin."
            };

            foreach (var (napaka, pricakovano) in napake)
            {
                Assert.AreEqual(pricakovano, napaka.Description);
                Assert.IsFalse(string.IsNullOrEmpty(napaka.Code));
            }
        }

        // ---------- IdentitetaNastavitve ----------

        [TestMethod]
        public void Test_Nastavi_NastaviPravilaZaGeslaInRacune()
        {
            var moznosti = new IdentityOptions();

            IdentitetaNastavitve.Nastavi(moznosti);

            Assert.AreEqual(8, moznosti.Password.RequiredLength);
            Assert.IsTrue(moznosti.Password.RequireDigit);
            Assert.IsTrue(moznosti.Password.RequireLowercase);
            Assert.IsFalse(moznosti.Password.RequireUppercase);
            Assert.IsFalse(moznosti.Password.RequireNonAlphanumeric);
            Assert.IsTrue(moznosti.User.RequireUniqueEmail);
            Assert.IsFalse(moznosti.SignIn.RequireConfirmedAccount);
            Assert.AreEqual(5, moznosti.Lockout.MaxFailedAccessAttempts);
        }

        // ---------- DemoPodatki ----------

        [TestMethod]
        public async Task Test_DemoPodatki_UstvariVlogeRacuneInRezervacije()
        {
            using var baza = new TestnaBaza();
            ZacetniPodatki.Napolni(baza.Kontekst);
            var uporabniki = TestnaIdentiteta.UserManager(baza);
            var cas = new FiksniCas(new DateTime(2026, 12, 14, 10, 0, 0));

            await DemoPodatki.NapolniAsync(baza.Kontekst, uporabniki, TestnaIdentiteta.RoleManager(baza), cas);

            foreach (var (email, ime, _, vloga) in DemoPodatki.Racuni)
            {
                var uporabnik = await uporabniki.FindByEmailAsync(email);
                Assert.IsNotNull(uporabnik, email);
                Assert.AreEqual(ime, uporabnik.Ime);
                Assert.IsTrue(await uporabniki.CheckPasswordAsync(uporabnik, DemoPodatki.GesloDemo));
                Assert.IsTrue(await uporabniki.IsInRoleAsync(uporabnik, vloga));
            }

            foreach (var (email, _, _, aktiven) in DemoPodatki.DodatniUporabniki)
            {
                var uporabnik = await uporabniki.FindByEmailAsync(email);
                Assert.IsNotNull(uporabnik, email);
                Assert.AreEqual(aktiven, uporabnik.Aktiven);
                Assert.IsTrue(await uporabniki.IsInRoleAsync(uporabnik, Vloge.Uporabnik));
            }

            Assert.IsTrue(DemoPodatki.DodatniUporabniki.Any(u => !u.Aktiven));

            var marko = await uporabniki.FindByEmailAsync("upravljalec@demo.si");
            Assert.IsTrue(baza.Kontekst.SportniProstori.All(p => p.UpravljalecId == marko!.Id));

            var ana = await uporabniki.FindByEmailAsync("uporabnik@demo.si");
            var rezervacije = baza.Kontekst.Rezervacije.ToList();
            Assert.AreEqual(5, rezervacije.Count);
            Assert.IsTrue(rezervacije.All(r => r.UporabnikId == ana!.Id));
            Assert.IsTrue(rezervacije.Any(r => r.Status == StatusRezervacije.Preklicana));
            Assert.IsTrue(rezervacije.Any(r => r.Zacetek < cas.GetLocalNow().DateTime));
        }

        [TestMethod]
        public async Task Test_DemoPodatki_DrugiZagon_NicNePodvoji()
        {
            using var baza = new TestnaBaza();
            ZacetniPodatki.Napolni(baza.Kontekst);
            var uporabniki = TestnaIdentiteta.UserManager(baza);
            var vloge = TestnaIdentiteta.RoleManager(baza);
            var cas = new FiksniCas(new DateTime(2026, 12, 14, 10, 0, 0));

            await DemoPodatki.NapolniAsync(baza.Kontekst, uporabniki, vloge, cas);
            await DemoPodatki.NapolniAsync(baza.Kontekst, uporabniki, vloge, cas);

            Assert.AreEqual(DemoPodatki.Racuni.Length + DemoPodatki.DodatniUporabniki.Length, uporabniki.Users.Count());
            Assert.AreEqual(3, vloge.Roles.Count());
            Assert.AreEqual(5, baza.Kontekst.Rezervacije.Count());
        }

        [TestMethod]
        public async Task Test_DemoPodatki_BrezProstorov_BrezRezervacij()
        {
            using var baza = new TestnaBaza();

            await DemoPodatki.NapolniAsync(baza.Kontekst, TestnaIdentiteta.UserManager(baza),
                TestnaIdentiteta.RoleManager(baza), new FiksniCas(new DateTime(2026, 12, 14, 10, 0, 0)));

            Assert.AreEqual(0, baza.Kontekst.Rezervacije.Count());
        }

        // ---------- ApplicationUser ----------

        [TestMethod]
        public void Test_ApplicationUser_PolnoIme()
        {
            Assert.AreEqual("Ana Novak", new ApplicationUser { Ime = "Ana", Priimek = "Novak" }.PolnoIme);
            Assert.AreEqual("Ana", new ApplicationUser { Ime = "Ana" }.PolnoIme);
        }
    }
}
