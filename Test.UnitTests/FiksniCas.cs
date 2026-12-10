namespace Test.UnitTests
{
    /// <summary>
    /// Ura za teste: vedno vrne isti trenutek, da so testi neodvisni od dejanskega časa.
    /// Lokalni pas je UTC, zato je "lokalni čas" kar podani čas.
    /// </summary>
    internal sealed class FiksniCas : TimeProvider
    {
        private readonly DateTime _lokalniCas;

        public FiksniCas(DateTime lokalniCas)
        {
            _lokalniCas = lokalniCas;
        }

        public override DateTimeOffset GetUtcNow() => new(_lokalniCas, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
