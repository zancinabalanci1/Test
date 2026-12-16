namespace Test.Services
{
    // Trenutni čas po slovenskem času, ker strežnik teče v UTC.
    public sealed class SlovenskiCas : TimeProvider
    {
        public const string IdCasovnegaPasu = "Europe/Ljubljana";

        private readonly TimeZoneInfo _casovniPas = NajdiCasovniPas(IdCasovnegaPasu);

        public override TimeZoneInfo LocalTimeZone => _casovniPas;

        // Vrne časovni pas z danim Id-jem ali lokalni pas sistema, če ga ni.
        public static TimeZoneInfo NajdiCasovniPas(string id) =>
            TimeZoneInfo.TryFindSystemTimeZoneById(id, out var pas) ? pas : TimeZoneInfo.Local;
    }
}
