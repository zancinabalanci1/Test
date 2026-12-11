using Microsoft.AspNetCore.Identity;

namespace Test.Services
{
    /// <summary>
    /// Pravila za uporabniške račune in gesla. Uporablja jih aplikacija in testi, da veljajo ista pravila.
    /// </summary>
    public static class IdentitetaNastavitve
    {
        public const int NajkrajseGeslo = 8;

        public static void Nastavi(IdentityOptions moznosti)
        {
            // US-01: dovolj varno geslo – vsaj 8 znakov, mala črka in števka.
            moznosti.Password.RequiredLength = NajkrajseGeslo;
            moznosti.Password.RequireDigit = true;
            moznosti.Password.RequireLowercase = true;
            moznosti.Password.RequireUppercase = false;
            moznosti.Password.RequireNonAlphanumeric = false;

            // En e-poštni naslov = en račun.
            moznosti.User.RequireUniqueEmail = true;

            // Verifikacija e-pošte pride v US-05.
            moznosti.SignIn.RequireConfirmedAccount = false;

            // Zaklep računa po 5 napačnih poskusih prijave za 5 minut.
            moznosti.Lockout.MaxFailedAccessAttempts = 5;
            moznosti.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        }
    }
}
