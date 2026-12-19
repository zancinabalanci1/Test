using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Test.Models
{
    // Dnevi v tednu kot zastavice, da lahko cena velja za več dni hkrati (US-22).
    [Flags]
    public enum DneviTedna
    {
        Noben = 0,
        Ponedeljek = 1,
        Torek = 2,
        Sreda = 4,
        Četrtek = 8,
        Petek = 16,
        Sobota = 32,
        Nedelja = 64,
        Delavniki = Ponedeljek | Torek | Sreda | Četrtek | Petek,
        Vikend = Sobota | Nedelja,
        VsiDnevi = Delavniki | Vikend
    }

    // Delovni čas prostora za en dan v tednu, ki se razlikuje od privzetega (US-22).
    public class DelovniDan
    {
        public int Id { get; set; }

        public DneviTedna Dan { get; set; }

        public bool Zaprto { get; set; }

        public TimeOnly Od { get; set; }

        public TimeOnly Do { get; set; }
    }

    // Cena za izbrane dni in uro (npr. vikend 18:00–23:00), sicer velja osnovna cena (US-22).
    public class CenovnoObdobje
    {
        public int Id { get; set; }

        public DneviTedna Dnevi { get; set; }

        public TimeOnly Od { get; set; }

        public TimeOnly Do { get; set; }

        [Range(0, 1000)]
        public decimal CenaNaUro { get; set; }
    }

    // Pravila urnika in cenika (US-22).
    public static class Urnik
    {
        private static readonly CultureInfo Sl = CultureInfo.InvariantCulture;

        // Dnevi v vrstnem redu ponedeljek–nedelja.
        public static readonly IReadOnlyList<DneviTedna> Teden =
        [
            DneviTedna.Ponedeljek, DneviTedna.Torek, DneviTedna.Sreda, DneviTedna.Četrtek,
            DneviTedna.Petek, DneviTedna.Sobota, DneviTedna.Nedelja
        ];

        // Ponujene izbire dni v ceniku.
        public static readonly IReadOnlyList<DneviTedna> IzbireDni =
            [DneviTedna.VsiDnevi, DneviTedna.Delavniki, DneviTedna.Vikend, .. Teden];

        public static DneviTedna Dan(DayOfWeek dan) =>
            dan == DayOfWeek.Sunday ? DneviTedna.Nedelja : (DneviTedna)(1 << ((int)dan - 1));

        public static bool JeEnDan(DneviTedna dnevi) => Teden.Contains(dnevi);

        // Delovni čas na izbrani dan v tednu (privzeti, če dan nima posebnega urnika).
        public static (bool Odprto, TimeOnly Od, TimeOnly Do) DelovniCas(SportniProstor prostor, DayOfWeek dan) =>
            DelovniCas(prostor, Dan(dan));

        public static (bool Odprto, TimeOnly Od, TimeOnly Do) DelovniCas(SportniProstor prostor, DneviTedna dan)
        {
            var poseben = prostor.DelovniDnevi.FirstOrDefault(d => d.Dan == dan);
            return poseben is null
                ? (true, prostor.DelovniCasOd, prostor.DelovniCasDo)
                : (!poseben.Zaprto, poseben.Od, poseben.Do);
        }

        // Cena ure, ki se začne ob danem času.
        public static decimal CenaUre(SportniProstor prostor, DateTime zacetekUre)
        {
            var dan = Dan(zacetekUre.DayOfWeek);
            var ura = TimeOnly.FromDateTime(zacetekUre);
            return prostor.Ceniki.FirstOrDefault(c => (c.Dnevi & dan) != 0 && ura >= c.Od && ura < c.Do)?.CenaNaUro
                ?? prostor.CenaNaUro;
        }

        public static string Cas(TimeOnly od, TimeOnly doo) =>
            od.ToString("HH:mm", Sl) + " – " + doo.ToString("HH:mm", Sl);

        public static string Opis(DneviTedna dnevi) => dnevi switch
        {
            DneviTedna.VsiDnevi => "vsak dan",
            DneviTedna.Delavniki => "pon–pet",
            DneviTedna.Vikend => "sob–ned",
            _ => string.Join(", ", Teden.Where(d => (dnevi & d) != 0).Select(Ime))
        };

        public static string Ime(DneviTedna dan) => dan switch
        {
            DneviTedna.Ponedeljek => "ponedeljek",
            DneviTedna.Torek => "torek",
            DneviTedna.Sreda => "sreda",
            DneviTedna.Četrtek => "četrtek",
            DneviTedna.Petek => "petek",
            DneviTedna.Sobota => "sobota",
            _ => "nedelja"
        };

        // Npr. "ob nedeljah".
        public static string ObDnevih(DneviTedna dan) => dan switch
        {
            DneviTedna.Ponedeljek => "ob ponedeljkih",
            DneviTedna.Torek => "ob torkih",
            DneviTedna.Sreda => "ob sredah",
            DneviTedna.Četrtek => "ob četrtkih",
            DneviTedna.Petek => "ob petkih",
            DneviTedna.Sobota => "ob sobotah",
            _ => "ob nedeljah"
        };
    }
}
