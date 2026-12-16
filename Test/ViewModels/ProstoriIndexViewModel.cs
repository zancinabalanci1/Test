using Test.Models;

namespace Test.ViewModels
{
    // Podatki za stran s seznamom športnih prostorov.
    public class ProstoriIndexViewModel
    {
        public IskanjeProstorov Iskanje { get; set; } = new();

        public IReadOnlyList<SportniProstor> Prostori { get; set; } = [];

        // Vsa mesta, v katerih so prostori (za spustni seznam).
        public IReadOnlyList<string> Mesta { get; set; } = [];

        // Naslovna fotografija prostora: prostorId → slikaId (US-08).
        public IReadOnlyDictionary<int, int> NaslovneSlike { get; set; } = new Dictionary<int, int>();
    }
}
