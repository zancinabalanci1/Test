using Test.Models;

namespace Test.ViewModels
{
    // Rezervacije prijavljenega uporabnika (US-15).
    public class MojeRezervacijeViewModel
    {
        // Aktivne prihodnje rezervacije, ki jih je mogoče preklicati (US-14).
        public IReadOnlyList<Rezervacija> Prihajajoce { get; init; } = [];

        // Pretekle, preklicane in zavrnjene rezervacije.
        public IReadOnlyList<Rezervacija> Zakljucene { get; init; } = [];

        // Odločitve upravljalca, ki jih uporabnik še ni videl (US-24).
        public IReadOnlyList<Rezervacija> Obvestila { get; init; } = [];

        // Id-ji plačanih rezervacij (US-29).
        public IReadOnlySet<int> Placane { get; init; } = new HashSet<int>();

        public bool NimaRezervacij => Prihajajoce.Count == 0 && Zakljucene.Count == 0;
    }
}
