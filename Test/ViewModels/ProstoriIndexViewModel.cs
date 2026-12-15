using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Podatki za stran s seznamom športnih prostorov.
    /// </summary>
    public class ProstoriIndexViewModel
    {
        public IskanjeProstorov Iskanje { get; set; } = new();

        public IReadOnlyList<SportniProstor> Prostori { get; set; } = [];

        /// <summary>
        /// Vsa mesta, v katerih so prostori (za spustni seznam).
        /// </summary>
        public IReadOnlyList<string> Mesta { get; set; } = [];

        /// <summary>
        /// Naslovna fotografija prostora: prostorId → slikaId (US-08).
        /// </summary>
        public IReadOnlyDictionary<int, int> NaslovneSlike { get; set; } = new Dictionary<int, int>();
    }
}
