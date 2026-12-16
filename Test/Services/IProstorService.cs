using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    // Prosti termini danes in prvi prost termin v naslednjih dneh (US-08).
    public record RazpolozljivostProstora(int ProstihDanes, DateTime? PrviProstTermin)
    {
        // Koliko dni vnaprej iščemo prvi prost termin.
        public const int DniVnaprej = 7;
    }

    // Poslovna logika za iskanje in pregled športnih prostorov.
    public interface IProstorService
    {
        // Vrne aktivne prostore, ki ustrezajo iskalnim pogojem (US-06, US-07).
        Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje);

        // Vrne aktiven prostor z danim Id-jem ali null, če ne obstaja (US-08).
        Task<SportniProstor?> PridobiAsync(int id);

        // Mesta z aktivnimi prostori, po abecedi.
        Task<IReadOnlyList<string>> PridobiMestaAsync();

        // Prosti termini danes in prvi prost termin (US-08).
        Task<RazpolozljivostProstora> PridobiRazpolozljivostAsync(SportniProstor prostor);
    }
}
