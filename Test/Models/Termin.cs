namespace Test.Models
{
    /// <summary>
    /// Stanje enournega termina v koledarju razpoložljivosti (US-11).
    /// </summary>
    public enum StanjeTermina
    {
        Prost = 0,
        Zaseden = 1,
        Pretekel = 2
    }

    /// <summary>
    /// En termin (časovno okno) v koledarju prostora.
    /// </summary>
    public record Termin(DateTime Zacetek, DateTime Konec, StanjeTermina Stanje)
    {
        public bool JeProst => Stanje == StanjeTermina.Prost;
    }

    /// <summary>
    /// Vsi termini enega dneva.
    /// </summary>
    public record DanKoledarja(DateOnly Datum, IReadOnlyList<Termin> Termini);
}
