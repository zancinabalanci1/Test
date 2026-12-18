using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    // Uspeh z rezervacijo ali napaka z razlogom.
    public record RezultatRezervacije(bool Uspeh, string? Napaka, Rezervacija? Rezervacija)
    {
        public static RezultatRezervacije Uspesno(Rezervacija rezervacija) => new(true, null, rezervacija);

        public static RezultatRezervacije Neuspesno(string napaka) => new(false, napaka, null);
    }

    // Cena termina ali razlog, zakaj ga ni mogoče rezervirati (US-30).
    public record RezultatIzracunaCene(SportniProstor? Prostor, IzracunCene? Izracun, string? Napaka);

    // Poslovna logika terminov in rezervacij.
    public interface IRezervacijaService
    {
        // Koledar terminov za več dni ali null, če prostor ne obstaja (US-11).
        Task<KoledarViewModel?> PridobiKoledarAsync(int prostorId, DateOnly zacetniDan, int steviloDni = 7);

        // Preveri termin in možna trajanja; null, če prostora ni (US-18, US-19).
        Task<NovaRezervacijaViewModel?> PripraviRezervacijoAsync(int prostorId, DateTime zacetek);

        // Ustvari rezervacijo za eno ali več ur (US-12, US-18, US-19).
        Task<RezultatRezervacije> UstvariAsync(int prostorId, DateTime zacetek, string uporabnikId, int trajanjeUr = 1);

        // Izračun cene termina pred rezervacijo (US-30).
        Task<RezultatIzracunaCene> IzracunajCenoAsync(int prostorId, DateTime zacetek, int trajanjeUr);

        // Vrne rezervacijo skupaj s prostorom ali null.
        Task<Rezervacija?> PridobiAsync(int id);

        // Vrne rezervacije uporabnika, ločene na prihajajoče in zaključene (US-15).
        Task<MojeRezervacijeViewModel> PridobiMojeRezervacijeAsync(string uporabnikId);

        // Prekliče prihajajočo rezervacijo (US-14).
        Task<RezultatRezervacije> PrekliciAsync(int id, string uporabnikId);
    }
}
