using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Test.Models;

namespace Test.Services
{
    // Ovoj okrog SignInManagerja, da lahko kontroler testiramo brez seje (US-02).
    public interface IPrijavaService
    {
        Task<SignInResult> PrijaviZGeslomAsync(string email, string geslo, bool zapomniSi);

        Task PrijaviAsync(ApplicationUser uporabnik);

        Task OdjaviAsync();
    }

    // Izključeno iz pokritosti: samo klici ogrodja, ki potrebujejo pravo sejo.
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
