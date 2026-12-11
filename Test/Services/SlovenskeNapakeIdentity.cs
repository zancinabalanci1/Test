using Microsoft.AspNetCore.Identity;

namespace Test.Services
{
    /// <summary>
    /// Sporočila o napakah pri registraciji in urejanju uporabnika v slovenščini (US-01).
    /// </summary>
    public class SlovenskeNapakeIdentity : IdentityErrorDescriber
    {
        private static IdentityError Napaka(string koda, string opis) => new() { Code = koda, Description = opis };

        public override IdentityError DefaultError() =>
            Napaka(nameof(DefaultError), "Prišlo je do nepričakovane napake.");

        public override IdentityError DuplicateEmail(string email) =>
            Napaka(nameof(DuplicateEmail), $"Uporabnik z e-poštnim naslovom {email} že obstaja.");

        public override IdentityError DuplicateUserName(string userName) =>
            Napaka(nameof(DuplicateUserName), $"Uporabniško ime {userName} je že zasedeno.");

        public override IdentityError InvalidEmail(string? email) =>
            Napaka(nameof(InvalidEmail), $"E-poštni naslov {email} ni veljaven.");

        public override IdentityError InvalidUserName(string? userName) =>
            Napaka(nameof(InvalidUserName), $"Uporabniško ime {userName} ni veljavno.");

        public override IdentityError PasswordTooShort(int length) =>
            Napaka(nameof(PasswordTooShort), $"Geslo mora imeti vsaj {length} znakov.");

        public override IdentityError PasswordRequiresDigit() =>
            Napaka(nameof(PasswordRequiresDigit), "Geslo mora vsebovati vsaj eno števko (0–9).");

        public override IdentityError PasswordRequiresLower() =>
            Napaka(nameof(PasswordRequiresLower), "Geslo mora vsebovati vsaj eno malo črko.");

        public override IdentityError PasswordRequiresUpper() =>
            Napaka(nameof(PasswordRequiresUpper), "Geslo mora vsebovati vsaj eno veliko črko.");

        public override IdentityError PasswordRequiresNonAlphanumeric() =>
            Napaka(nameof(PasswordRequiresNonAlphanumeric), "Geslo mora vsebovati vsaj en poseben znak.");

        public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
            Napaka(nameof(PasswordRequiresUniqueChars), $"Geslo mora vsebovati vsaj {uniqueChars} različnih znakov.");

        public override IdentityError PasswordMismatch() =>
            Napaka(nameof(PasswordMismatch), "Geslo ni pravilno.");

        public override IdentityError UserAlreadyInRole(string role) =>
            Napaka(nameof(UserAlreadyInRole), $"Uporabnik že ima vlogo {role}.");

        public override IdentityError UserNotInRole(string role) =>
            Napaka(nameof(UserNotInRole), $"Uporabnik nima vloge {role}.");
    }
}
