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
    }
}
