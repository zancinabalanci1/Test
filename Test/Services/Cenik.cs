using Test.Models;

namespace Test.Services
{
    // Ena ura rezervacije in njena cena.
    public record PostavkaCene(DateTime Od, DateTime Do, decimal Cena);

    // Izračun cene rezervacije po urah (US-30).
    public record IzracunCene(decimal CenaNaUro, int Ure, IReadOnlyList<PostavkaCene> Postavke)
    {
        public decimal Skupaj => Postavke.Sum(p => p.Cena);
    }

    // Veljavni cenik prostora; edino mesto, kjer se računa cena rezervacije (US-30).
    public static class Cenik
    {
        public static IzracunCene Izracunaj(SportniProstor prostor, DateTime zacetek, int ure)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(ure, 1);

            // Vsako uro obračunamo posebej, da lahko posebni ceniki (US-22) veljajo le za del termina.
            var postavke = Enumerable.Range(0, ure)
                .Select(i => new PostavkaCene(zacetek.AddHours(i), zacetek.AddHours(i + 1), Urnik.CenaUre(prostor, zacetek.AddHours(i))))
                .ToList();

            return new IzracunCene(prostor.CenaNaUro, ure, postavke);
        }
    }
}
