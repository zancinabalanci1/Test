using Test.Models;
using Test.Services;

namespace Test.ViewModels
{
    /// <summary>
    /// Podrobnosti športnega prostora s fotografijami in razpoložljivostjo (US-08).
    /// </summary>
    public class PodrobnostiProstoraViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public IReadOnlyList<int> Slike { get; init; } = [];

        public required RazpolozljivostProstora Razpolozljivost { get; init; }
    }

    /// <summary>
    /// Stran, na kateri upravljalec ureja fotografije svojega prostora (US-08).
    /// </summary>
    public class SlikeProstoraViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public IReadOnlyList<int> Slike { get; init; } = [];
    }
}
