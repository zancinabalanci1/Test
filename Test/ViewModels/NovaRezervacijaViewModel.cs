using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Podatki za stran, kjer uporabnik izbere trajanje in potrdi rezervacijo (US-12, US-19).
    /// </summary>
    public class NovaRezervacijaViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public required DateTime Zacetek { get; init; }

        /// <summary>
        /// Trajanja (v urah), ki jih je mogoče izbrati: omejena z najdaljšim dovoljenim trajanjem,
        /// zaprtjem prostora in naslednjo zasedeno uro.
        /// </summary>
        public IReadOnlyList<int> MoznaTrajanja { get; init; } = [];

        /// <summary>
        /// Razlog, zakaj termina ni mogoče rezervirati (null, če je termin prost).
        /// </summary>
        public string? Napaka { get; init; }

        /// <summary>
        /// Teden v koledarju, s katerega je uporabnik prišel (za gumb Nazaj).
        /// </summary>
        public DateOnly? Od { get; set; }

        public decimal Cena(int ure) => Prostor.CenaNaUro * ure;
    }
}
