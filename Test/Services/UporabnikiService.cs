using Microsoft.AspNetCore.Identity;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    /// <summary>
    /// Rezultat registracije: uspeh ali napake ter ustvarjeni uporabnik.
    /// </summary>
    public record RezultatRegistracije(IdentityResult Rezultat, ApplicationUser? Uporabnik);

    /// <summary>
    /// Registracija in osebni podatki uporabnikov (US-01, US-04).
    /// </summary>
    public interface IUporabnikiService
    {
        Task<RezultatRegistracije> RegistrirajAsync(RegistracijaViewModel podatki);

        Task<ProfilViewModel?> PridobiProfilAsync(string uporabnikId);

        /// <summary>
        /// Shrani spremenjene osebne podatke. Vrne null, če uporabnik ne obstaja.
        /// </summary>
        Task<IdentityResult?> PosodobiProfilAsync(string uporabnikId, ProfilViewModel podatki);

        /// <summary>
        /// Ali je račun z danim e-poštnim naslovom deaktiviran (US-42).
        /// </summary>
        Task<bool> JeDeaktiviranAsync(string email);
    }

    public class UporabnikiService : IUporabnikiService
    {
        private readonly UserManager<ApplicationUser> _uporabniki;

        public UporabnikiService(UserManager<ApplicationUser> uporabniki)
        {
            _uporabniki = uporabniki;
        }

        public async Task<RezultatRegistracije> RegistrirajAsync(RegistracijaViewModel podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var email = podatki.Email.Trim();
            var uporabnik = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Ime = podatki.Ime.Trim(),
                Priimek = podatki.Priimek.Trim()
            };

            var rezultat = await _uporabniki.CreateAsync(uporabnik, podatki.Geslo);
            if (!rezultat.Succeeded)
            {
                // Uporabniško ime je enako e-pošti, zato Identity isto napako javi dvakrat.
                // Uporabniku pokažemo samo sporočilo o e-pošti.
                var napake = rezultat.Errors
                    .Where(e => e.Code != nameof(IdentityErrorDescriber.DuplicateUserName))
                    .ToArray();
                return new RezultatRegistracije(IdentityResult.Failed(napake), null);
            }

            // Vsak nov uporabnik dobi osnovno vlogo (US-03).
            await _uporabniki.AddToRoleAsync(uporabnik, Vloge.Uporabnik);
            return new RezultatRegistracije(rezultat, uporabnik);
        }

        public async Task<ProfilViewModel?> PridobiProfilAsync(string uporabnikId)
        {
            var uporabnik = await _uporabniki.FindByIdAsync(uporabnikId);
            if (uporabnik is null)
            {
                return null;
            }

            return new ProfilViewModel
            {
                Email = uporabnik.Email!,
                Ime = uporabnik.Ime,
                Priimek = uporabnik.Priimek,
                Telefon = uporabnik.PhoneNumber,
                VlogeUporabnika = (await _uporabniki.GetRolesAsync(uporabnik)).Order().ToList(),
                Ustvarjen = uporabnik.Ustvarjen
            };
        }

        public async Task<IdentityResult?> PosodobiProfilAsync(string uporabnikId, ProfilViewModel podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var uporabnik = await _uporabniki.FindByIdAsync(uporabnikId);
            if (uporabnik is null)
            {
                return null;
            }

            uporabnik.Ime = podatki.Ime.Trim();
            uporabnik.Priimek = podatki.Priimek.Trim();
            uporabnik.PhoneNumber = string.IsNullOrWhiteSpace(podatki.Telefon) ? null : podatki.Telefon.Trim();

            return await _uporabniki.UpdateAsync(uporabnik);
        }

        public async Task<bool> JeDeaktiviranAsync(string email)
        {
            var uporabnik = await _uporabniki.FindByEmailAsync(email);
            return uporabnik is { Aktiven: false };
        }
    }
}
