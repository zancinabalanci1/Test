using Test.Services;

namespace Test.ViewModels
{
    // Rezervacije za upravljalca (US-24).
    public class RezervacijeZaUpravljalcaViewModel
    {
        public bool SamoCakajoce { get; init; } = true;

        public IReadOnlyList<RezervacijaZaUpravljalca> Rezervacije { get; init; } = [];
    }
}
