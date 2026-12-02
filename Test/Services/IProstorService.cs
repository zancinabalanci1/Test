using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    /// <summary>
    /// Poslovna logika za iskanje in pregled športnih prostorov.
    /// </summary>
    public interface IProstorService
    {
        /// <summary>
        /// Vrne aktivne prostore, ki ustrezajo iskalnim pogojem (US-06, US-07).
        /// </summary>
        Task<IReadOnlyList<SportniProstor>> IsciAsync(IskanjeProstorov iskanje);

        /// <summary>
        /// Vrne aktiven prostor z danim Id-jem ali null, če ne obstaja (US-08).
        /// </summary>
        Task<SportniProstor?> PridobiAsync(int id);

        /// <summary>
        /// Vrne seznam mest (brez ponavljanja, po abecedi), v katerih so aktivni prostori.
        /// </summary>
        Task<IReadOnlyList<string>> PridobiMestaAsync();
    }
}
