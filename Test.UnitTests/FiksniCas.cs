namespace Test.UnitTests
{
    // Fiksna ura za teste (lokalni pas je UTC).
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
