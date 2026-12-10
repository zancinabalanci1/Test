namespace Test.Services
{
    /// <summary>
    /// Ura aplikacije po slovenskem času. Strežnik (Docker, Azure) teče v UTC,
    /// termini v prostorih pa so po lokalnem času, zato "zdaj" vedno računamo v pasu Europe/Ljubljana.
    /// </summary>
    public sealed class SlovenskiCas : TimeProvider
    {
        public const string IdCasovnegaPasu = "Europe/Ljubljana";

        private readonly TimeZoneInfo _casovniPas = NajdiCasovniPas(IdCasovnegaPasu);

        public override TimeZoneInfo LocalTimeZone => _casovniPas;

        /// <summary>
        /// Vrne časovni pas z danim Id-jem ali lokalni pas sistema, če ga ni.
        /// </summary>
        public static TimeZoneInfo NajdiCasovniPas(string id) =>
            TimeZoneInfo.TryFindSystemTimeZoneById(id, out var pas) ? pas : TimeZoneInfo.Local;
    }
}
