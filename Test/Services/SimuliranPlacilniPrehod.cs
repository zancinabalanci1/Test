namespace Test.Services
{
    // Simuliran plačilni prehod (US-29): pravega bremenjenja ni, izid določa testna številka kartice.
    public static class SimuliranPlacilniPrehod
    {
        public const string UspesnaKartica = "4242 4242 4242 4242";
        public const string ZavrnjenaKartica = "4000 0000 0000 0002";
        public const string BrezSredstevKartica = "4000 0000 0000 9995";

        // Samo števke (presledke in pomišljaje odstranimo).
        public static string Ocisti(string? stevilka) =>
            new((stevilka ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

        // Dolžina 13–19 števk in Luhnova kontrolna vsota.
        public static bool JeVeljavna(string? stevilka)
        {
            var tekst = stevilka ?? string.Empty;
            var stevke = Ocisti(tekst);
            if (stevke.Length is < 13 or > 19 || stevke.Length != tekst.Count(c => c is not (' ' or '-')))
            {
                return false;
            }

            var vsota = 0;
            for (var i = 0; i < stevke.Length; i++)
            {
                var s = stevke[stevke.Length - 1 - i] - '0';
                if (i % 2 == 1)
                {
                    s *= 2;
                    if (s > 9)
                    {
                        s -= 9;
                    }
                }

                vsota += s;
            }

            return vsota % 10 == 0;
        }

        // Npr. "Visa •••• 4242".
        public static string Oznaka(string stevilka)
        {
            var stevke = Ocisti(stevilka);
            var vrsta = stevke[0] switch
            {
                '4' => "Visa",
                '5' => "Mastercard",
                '3' => "American Express",
                _ => "Kartica"
            };
            return $"{vrsta} •••• {stevke[^4..]}";
        }

        // Kartica velja do konca meseca veljavnosti (oblika MM/LL).
        public static bool JePotekla(string veljavnost, DateTime zdaj)
        {
            var mesec = int.Parse(veljavnost[..2]);
            var leto = 2000 + int.Parse(veljavnost[3..]);
            return new DateTime(leto, mesec, 1).AddMonths(1) <= zdaj;
        }

        // Bremenitev kartice; vrne napako ali null.
        public static string? Bremeni(string stevilka)
        {
            var stevke = Ocisti(stevilka);
            return stevke == Ocisti(ZavrnjenaKartica) ? "Banka je zavrnila kartico."
                : stevke == Ocisti(BrezSredstevKartica) ? "Na kartici ni dovolj sredstev."
                : null;
        }
    }
}
