using Test.Models;
using Test.Services;

namespace Test.ViewModels
{
    // Podrobnosti prostora (US-08).
    public class PodrobnostiProstoraViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public IReadOnlyList<int> Slike { get; init; } = [];

        public required RazpolozljivostProstora Razpolozljivost { get; init; }
    }

    // Stran, na kateri upravljalec ureja fotografije svojega prostora (US-08).
    public class SlikeProstoraViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public IReadOnlyList<int> Slike { get; init; } = [];
    }
}
