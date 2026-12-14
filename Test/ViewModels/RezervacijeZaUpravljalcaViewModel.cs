using Test.Services;

namespace Test.ViewModels
{
    /// <summary>
    /// Seznam rezervacij za upravljalca: samo čakajoče ali vse prihajajoče (US-24).
    /// </summary>
    public class RezervacijeZaUpravljalcaViewModel
    {
        public bool SamoCakajoce { get; init; } = true;

        public IReadOnlyList<RezervacijaZaUpravljalca> Rezervacije { get; init; } = [];
    }
}
