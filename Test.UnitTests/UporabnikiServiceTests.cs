using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.UnitTests
{
    [TestClass]
    public sealed class UporabnikiServiceTests
    {
        private static RegistracijaViewModel Obrazec(string email = "ana@primer.si", string geslo = "geslo123") => new()
        {
            Ime = "  Ana ",
            Priimek = " Novak  ",
            Email = $"  {email} ",
            Geslo = geslo,
            PotrditevGesla = geslo
        };

        private static async Task<(UporabnikiService Service, Microsoft.AspNetCore.Identity.UserManager<ApplicationUser> Manager)> Pripravi(TestnaBaza baza)
        {
            await TestnaIdentiteta.UstvariVlogeAsync(baza);
            var manager = TestnaIdentiteta.UserManager(baza);
            return (new UporabnikiService(manager), manager);
        }

        // ---------- RegistrirajAsync (US-01) ----------

        [TestMethod]
        public async Task Test_RegistrirajAsync_VeljavniPodatki_ShraniUporabnikaZVlogo()
        {
            using var baza = new TestnaBaza();
            var (service, manager) = await Pripravi(baza);

            var rezultat = await service.RegistrirajAsync(Obrazec());

            Assert.IsTrue(rezultat.Rezultat.Succeeded);
            Assert.IsNotNull(rezultat.Uporabnik);
            var shranjen = await manager.FindByEmailAsync("ana@primer.si");
            Assert.IsNotNull(shranjen);
            Assert.AreEqual("Ana", shranjen.Ime);
            Assert.AreEqual("Novak", shranjen.Priimek);
            Assert.AreEqual("Ana Novak", shranjen.PolnoIme);
            Assert.AreEqual("ana@primer.si", shranjen.UserName);
            Assert.IsTrue(shranjen.Aktiven);
            Assert.IsTrue(await manager.CheckPasswordAsync(shranjen, "geslo123"));
            Assert.IsTrue(await manager.IsInRoleAsync(shranjen, Vloge.Uporabnik));
        }

        [TestMethod]
        public async Task Test_RegistrirajAsync_ObstojecEmail_VrneSlovenskoNapako()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);
            await service.RegistrirajAsync(Obrazec());

            var rezultat = await service.RegistrirajAsync(Obrazec());

            Assert.IsFalse(rezultat.Rezultat.Succeeded);
            Assert.IsNull(rezultat.Uporabnik);
            Assert.AreEqual("Uporabnik z e-poštnim naslovom ana@primer.si že obstaja.", rezultat.Rezultat.Errors.Single().Description);
        }

        [TestMethod]
        [DataRow("kratk1", "Geslo mora imeti vsaj 8 znakov.")]
        [DataRow("brezstevk", "Geslo mora vsebovati vsaj eno števko (0–9).")]
        [DataRow("12345678", "Geslo mora vsebovati vsaj eno malo črko.")]
        public async Task Test_RegistrirajAsync_PresibkoGeslo_VrneNapako(string geslo, string napaka)
        {
            using var baza = new TestnaBaza();
            var (service, manager) = await Pripravi(baza);

            var rezultat = await service.RegistrirajAsync(Obrazec(geslo: geslo));

            Assert.IsFalse(rezultat.Rezultat.Succeeded);
            Assert.IsTrue(rezultat.Rezultat.Errors.Any(e => e.Description == napaka));
            Assert.IsNull(await manager.FindByEmailAsync("ana@primer.si"));
        }

        [TestMethod]
        public async Task Test_RegistrirajAsync_NullPodatki_VrzeIzjemo()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.RegistrirajAsync(null!));
        }

        // ---------- PridobiProfilAsync / PosodobiProfilAsync (US-04) ----------

        [TestMethod]
        public async Task Test_PridobiProfilAsync_ObstojecUporabnik_VrneOsebnePodatke()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);
            var uporabnik = (await service.RegistrirajAsync(Obrazec())).Uporabnik!;

            var profil = await service.PridobiProfilAsync(uporabnik.Id);

            Assert.IsNotNull(profil);
            Assert.AreEqual("ana@primer.si", profil.Email);
            Assert.AreEqual("Ana", profil.Ime);
            Assert.AreEqual("Novak", profil.Priimek);
            Assert.IsNull(profil.Telefon);
            CollectionAssert.AreEqual(new[] { Vloge.Uporabnik }, profil.VlogeUporabnika.ToArray());
            Assert.AreEqual(uporabnik.Ustvarjen, profil.Ustvarjen);
        }

        [TestMethod]
        public async Task Test_PridobiProfilAsync_NeobstojecUporabnik_VrneNull()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            Assert.IsNull(await service.PridobiProfilAsync("ne-obstaja"));
        }

        [TestMethod]
        public async Task Test_PosodobiProfilAsync_NoviPodatki_ShraniInPrikaze()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);
            var uporabnik = (await service.RegistrirajAsync(Obrazec())).Uporabnik!;

            var rezultat = await service.PosodobiProfilAsync(uporabnik.Id,
                new ProfilViewModel { Ime = " Anja ", Priimek = "Kovač", Telefon = " 041 123 456 " });

            Assert.IsTrue(rezultat!.Succeeded);
            var profil = await service.PridobiProfilAsync(uporabnik.Id);
            Assert.AreEqual("Anja", profil!.Ime);
            Assert.AreEqual("Kovač", profil.Priimek);
            Assert.AreEqual("041 123 456", profil.Telefon);
        }

        [TestMethod]
        public async Task Test_PosodobiProfilAsync_PrazenTelefon_ShraniBrezTelefona()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);
            var uporabnik = (await service.RegistrirajAsync(Obrazec())).Uporabnik!;
            await service.PosodobiProfilAsync(uporabnik.Id, new ProfilViewModel { Ime = "Ana", Priimek = "Novak", Telefon = "041 123 456" });

            await service.PosodobiProfilAsync(uporabnik.Id, new ProfilViewModel { Ime = "Ana", Priimek = "Novak", Telefon = "   " });

            Assert.IsNull((await service.PridobiProfilAsync(uporabnik.Id))!.Telefon);
        }

        [TestMethod]
        public async Task Test_PosodobiProfilAsync_NeobstojecUporabnik_VrneNull()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            Assert.IsNull(await service.PosodobiProfilAsync("ne-obstaja", new ProfilViewModel { Ime = "A", Priimek = "B" }));
        }

        [TestMethod]
        public async Task Test_PosodobiProfilAsync_NullPodatki_VrzeIzjemo()
        {
            using var baza = new TestnaBaza();
            var (service, _) = await Pripravi(baza);

            await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => service.PosodobiProfilAsync("x", null!));
        }

        // ---------- JeDeaktiviranAsync (US-42) ----------

        [TestMethod]
        public async Task Test_JeDeaktiviranAsync_AktivenNeaktivenInNeobstojec()
        {
            using var baza = new TestnaBaza();
            var (service, manager) = await Pripravi(baza);
            var uporabnik = (await service.RegistrirajAsync(Obrazec())).Uporabnik!;

            Assert.IsFalse(await service.JeDeaktiviranAsync("ana@primer.si"));
            Assert.IsFalse(await service.JeDeaktiviranAsync("ne-obstaja@primer.si"));

            uporabnik.Aktiven = false;
            await manager.UpdateAsync(uporabnik);

            Assert.IsTrue(await service.JeDeaktiviranAsync("ana@primer.si"));
        }
    }
}
