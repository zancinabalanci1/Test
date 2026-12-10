using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Rezervacije prijavljenega uporabnika (US-15).
    /// </summary>
    public class MojeRezervacijeViewModel
    {
        /// <summary>
        /// Aktivne rezervacije, ki se še niso začele – te je mogoče preklicati (US-14).
        /// Razvrščene od najbližje naprej.
        /// </summary>
        public IReadOnlyList<Rezervacija> Prihajajoce { get; init; } = [];

        /// <summary>
        /// Pretekle, preklicane in zavrnjene rezervacije. Razvrščene od najnovejše nazaj.
        /// </summary>
        public IReadOnlyList<Rezervacija> Zakljucene { get; init; } = [];

        public bool NimaRezervacij => Prihajajoce.Count == 0 && Zakljucene.Count == 0;
    }
}
