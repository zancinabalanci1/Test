using Test.Models;

namespace Test.Services
{
    // Zasedenost enournih terminov prostora v obdobju (US-23, US-40).
    public record Zasedenost(int Terminov, int Zasedenih, int Blokiranih)
    {
        public static readonly Zasedenost Prazna = new(0, 0, 0);

        public int Prostih => Terminov - Zasedenih - Blokiranih;

        // Delež zasedenih med termini, ki so bili na voljo (blokirani niso všteti).
        public double Odstotek => Terminov - Blokiranih == 0 ? 0 : Math.Round(100.0 * Zasedenih / (Terminov - Blokiranih), 1);

        public static Zasedenost operator +(Zasedenost a, Zasedenost b) =>
            new(a.Terminov + b.Terminov, a.Zasedenih + b.Zasedenih, a.Blokiranih + b.Blokiranih);

        // Termin je zaseden, če ga prekriva aktivna rezervacija, sicer blokiran, če ga prekriva blokada.
        public static Zasedenost Izracunaj(
            SportniProstor prostor, DateOnly od, DateOnly doVkljucno,
            IReadOnlyCollection<(DateTime Zacetek, DateTime Konec)> rezervacije,
            IReadOnlyCollection<(DateTime Zacetek, DateTime Konec)> blokade)
        {
            int terminov = 0, zasedenih = 0, blokiranih = 0;
            for (var dan = od; dan <= doVkljucno; dan = dan.AddDays(1))
            {
                foreach (var (zacetek, konec) in RezervacijaService.TerminiDneva(prostor, dan))
                {
                    terminov++;
                    if (rezervacije.Any(r => r.Zacetek < konec && r.Konec > zacetek))
                    {
                        zasedenih++;
                    }
                    else if (blokade.Any(b => b.Zacetek < konec && b.Konec > zacetek))
                    {
                        blokiranih++;
                    }
                }
            }

            return new Zasedenost(terminov, zasedenih, blokiranih);
        }
    }
}
