using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Test.Models;

namespace Test.Services
{
    /// <summary>
    /// Prijava in odjava (US-02). Tanek ovoj okrog SignInManager-ja iz ASP.NET Core Identity,
    /// da lahko kontroler testiramo brez prave seje in piškotkov.
    /// </summary>
    public interface IPrijavaService
    {
        Task<SignInResult> PrijaviZGeslomAsync(string email, string geslo, bool zapomniSi);

        Task PrijaviAsync(ApplicationUser uporabnik);

        Task OdjaviAsync();
    }

    /// <summary>
    /// Izključeno iz pokritosti: vsebuje samo klice ogrodja (SignInManager), ki potrebujejo
    /// pravo HTTP sejo. Logiko prijave pokrivajo testi kontrolerja RacunController.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public class PrijavaService : IPrijavaService
    {
        private readonly SignInManager<ApplicationUser> _prijava;

        public PrijavaService(SignInManager<ApplicationUser> prijava)
        {
            _prijava = prijava;
        }

        public Task<SignInResult> PrijaviZGeslomAsync(string email, string geslo, bool zapomniSi) =>
            _prijava.PasswordSignInAsync(email.Trim(), geslo, zapomniSi, lockoutOnFailure: true);

        public Task PrijaviAsync(ApplicationUser uporabnik) =>
            _prijava.SignInAsync(uporabnik, isPersistent: false);

        public Task OdjaviAsync() => _prijava.SignOutAsync();
    }
}
