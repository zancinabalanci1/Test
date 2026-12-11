using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Test.Models;
using Test.Services;

namespace Test.UnitTests
{
    /// <summary>
    /// Pravi UserManager in RoleManager nad testno bazo v pomnilniku – z enakimi pravili kot v aplikaciji.
    /// </summary>
    internal static class TestnaIdentiteta
    {
        public static UserManager<ApplicationUser> UserManager(TestnaBaza baza)
        {
            var moznosti = new IdentityOptions();
            IdentitetaNastavitve.Nastavi(moznosti);

            return new UserManager<ApplicationUser>(
                new UserStore<ApplicationUser>(baza.Kontekst),
                Options.Create(moznosti),
                new PasswordHasher<ApplicationUser>(),
                [new UserValidator<ApplicationUser>(new SlovenskeNapakeIdentity())],
                [new PasswordValidator<ApplicationUser>(new SlovenskeNapakeIdentity())],
                new UpperInvariantLookupNormalizer(),
                new SlovenskeNapakeIdentity(),
                null!,
                NullLogger<UserManager<ApplicationUser>>.Instance);
        }

        public static RoleManager<IdentityRole> RoleManager(TestnaBaza baza) =>
            new(
                new RoleStore<IdentityRole>(baza.Kontekst),
                [new RoleValidator<IdentityRole>()],
                new UpperInvariantLookupNormalizer(),
                new SlovenskeNapakeIdentity(),
                NullLogger<RoleManager<IdentityRole>>.Instance);

        /// <summary>
        /// Ustvari vse vloge (v aplikaciji to naredi DemoPodatki ob zagonu).
        /// </summary>
        public static async Task UstvariVlogeAsync(TestnaBaza baza)
        {
            var vloge = RoleManager(baza);
            foreach (var vloga in Vloge.Vse)
            {
                await vloge.CreateAsync(new IdentityRole(vloga));
            }
        }
    }
}
