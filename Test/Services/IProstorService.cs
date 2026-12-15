using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    /// <summary>
    /// Razpoložljivost prostora za prikaz v podrobnostih (US-08):
    /// koliko terminov je danes še prostih in kdaj je prvi prost termin v naslednjih dneh.
    /// </summary>
    public record RazpolozljivostProstora(int ProstihDanes, DateTime? PrviProstTermin)
    {
        /// <summary>
        /// Koliko dni vnaprej iščemo prvi prost termin.
        /// </summary>
        public const int DniVnaprej = 7;
    }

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

        /// <summary>
        /// Število prostih terminov danes in prvi prost termin v naslednjih dneh (US-08).
        /// </summary>
        Task<RazpolozljivostProstora> PridobiRazpolozljivostAsync(SportniProstor prostor);
    }
}
