using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    /// <summary>
    /// Rezultat poskusa rezervacije: uspeh z novo rezervacijo ali napaka z razlogom.
    /// </summary>
    public record RezultatRezervacije(bool Uspeh, string? Napaka, Rezervacija? Rezervacija)
    {
        public static RezultatRezervacije Uspesno(Rezervacija rezervacija) => new(true, null, rezervacija);

        public static RezultatRezervacije Neuspesno(string napaka) => new(false, napaka, null);
    }

    /// <summary>
    /// Poslovna logika terminov in rezervacij.
    /// </summary>
    public interface IRezervacijaService
    {
        /// <summary>
        /// Vrne koledar prostih, zasedenih in preteklih terminov za več dni (US-11)
        /// ali null, če prostor ne obstaja.
        /// </summary>
        Task<KoledarViewModel?> PridobiKoledarAsync(int prostorId, DateOnly zacetniDan, int steviloDni = 7);

        /// <summary>
        /// Preveri izbrani začetni termin in izračuna, koliko ur je mogoče rezervirati (US-18, US-19).
        /// Vrne null, če prostor ne obstaja.
        /// </summary>
        Task<NovaRezervacijaViewModel?> PripraviRezervacijoAsync(int prostorId, DateTime zacetek);

        /// <summary>
        /// Ustvari enkratno rezervacijo za eno ali več zaporednih ur (US-12, US-18, US-19).
        /// </summary>
        Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId, int trajanjeUr = 1);

        /// <summary>
        /// Vrne rezervacijo skupaj s prostorom ali null.
        /// </summary>
        Task<Rezervacija?> PridobiAsync(int id);

        /// <summary>
        /// Vrne rezervacije uporabnika, ločene na prihajajoče in zaključene (US-15).
        /// </summary>
        Task<MojeRezervacijeViewModel> PridobiMojeRezervacijeAsync(string uporabnikId);

        /// <summary>
        /// Prekliče prihajajočo rezervacijo uporabnika in s tem sprosti termin (US-14).
        /// </summary>
        Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId);
    }
}
