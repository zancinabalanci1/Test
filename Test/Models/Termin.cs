namespace Test.Models
{
    // Stanje enournega termina v koledarju razpoložljivosti (US-11).
    public enum StanjeTermina
    {
        Prost = 0,
        Zaseden = 1,
        Pretekel = 2,
        Blokiran = 3
    }

    // En termin v koledarju; Razlog je izpolnjen pri blokiranem terminu (US-26).
    public record Termin(DateTime Zacetek, DateTime Konec, StanjeTermina Stanje, string? Razlog = null)
    {
        public bool JeProst => Stanje == StanjeTermina.Prost;
    }

    // Vsi termini enega dneva.
    public record DanKoledarja(DateOnly Datum, IReadOnlyList<Termin> Termini);
}
