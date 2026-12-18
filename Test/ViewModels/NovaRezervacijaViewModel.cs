using Test.Models;

namespace Test.ViewModels
{
    // Stran za potrditev nove rezervacije (US-12, US-19).
    public class NovaRezervacijaViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public required DateTime Zacetek { get; init; }

        // Možna trajanja v urah do zasedene ure, zaprtja ali največjega trajanja.
        public IReadOnlyList<int> MoznaTrajanja { get; init; } = [];

        // Razlog, zakaj termina ni mogoče rezervirati (null, če je termin prost).
        public string? Napaka { get; init; }

        // Teden v koledarju, s katerega je uporabnik prišel (za gumb Nazaj).
        public DateOnly? Od { get; set; }

        public decimal Cena(int ure) => Services.Cenik.Izracunaj(Prostor, Zacetek, ure).Skupaj;
    }
}
