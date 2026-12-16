namespace Test.Models
{
    // Stanje enournega termina v koledarju razpoložljivosti (US-11).
    public enum StanjeTermina
    {
        Prost = 0,
        Zaseden = 1,
        Pretekel = 2
    }

    // En termin (časovno okno) v koledarju prostora.
    public record Termin(DateTime Zacetek, DateTime Konec, StanjeTermina Stanje)
    {
        public bool JeProst => Stanje == StanjeTermina.Prost;
    }

    // Vsi termini enega dneva.
    public record DanKoledarja(DateOnly Datum, IReadOnlyList<Termin> Termini);
}
