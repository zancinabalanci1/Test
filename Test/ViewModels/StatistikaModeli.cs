using System.ComponentModel.DataAnnotations;
using Test.Models;
using Test.Services;

namespace Test.ViewModels
{
    // Izbira prostora in časovnega obdobja za statistiko zasedenosti (US-40).
    public class StatistikaPodatki : IValidatableObject
    {
        public const int PrivzetoDni = 30;
        public const int NajvecDni = 366;

        // Prazno pomeni vse prostore, ki jih izvajalec upravlja.
        [Display(Name = "Športni prostor")]
        public int? ProstorId { get; set; }

        [Display(Name = "Od")]
        public DateOnly? Od { get; set; }

        [Display(Name = "Do")]
        public DateOnly? Do { get; set; }

        // Brez datumov zadnjih 30 dni do danes; z enim samim datumom 30 dni od oziroma do njega.
        public (DateOnly Od, DateOnly Do) Obdobje(DateOnly danes)
        {
            var doo = Do ?? Od?.AddDays(PrivzetoDni - 1) ?? danes;
            return (Od ?? doo.AddDays(1 - PrivzetoDni), doo);
        }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Od is DateOnly od && Do is DateOnly doo)
            {
                if (doo < od)
                {
                    return [new ValidationResult("Končni datum mora biti enak ali poznejši od začetnega.", [nameof(Do)])];
                }

                if (doo.DayNumber - od.DayNumber >= NajvecDni)
                {
                    return [new ValidationResult($"Izbrano obdobje je lahko dolgo največ {NajvecDni} dni.", [nameof(Do)])];
                }
            }

            return [];
        }
    }

    // Število rezervacij v obdobju po statusih.
    public record StatusiRezervacij(int Skupaj, int Cakajocih, int Potrjenih, int Zavrnjenih, int Preklicanih)
    {
        public static StatusiRezervacij Iz(IReadOnlyCollection<StatusRezervacije> statusi) => new(
            statusi.Count,
            statusi.Count(s => s == StatusRezervacije.NeObdelana),
            statusi.Count(s => s == StatusRezervacije.Potrjena),
            statusi.Count(s => s == StatusRezervacije.Zavrnjena),
            statusi.Count(s => s == StatusRezervacije.Preklicana));
    }

    public record StatistikaProstora(int Id, string Naziv, StatusiRezervacij Rezervacije, decimal VrednostPotrjenih, Zasedenost Zasedenost);

    public record DanStatistike(DateOnly Datum, Zasedenost Zasedenost);

    public record Statistika(
        DateOnly Od,
        DateOnly Do,
        int Dni,
        StatusiRezervacij Rezervacije,
        decimal VrednostPotrjenih,
        Zasedenost Zasedenost,
        IReadOnlyList<StatistikaProstora> Prostori,
        IReadOnlyList<DanStatistike> Dnevi);

    public class StatistikaViewModel
    {
        public IReadOnlyList<SportniProstor> Prostori { get; set; } = [];

        public StatistikaPodatki Podatki { get; set; } = new();

        // Prazno, kadar izbrano obdobje ni veljavno.
        public Statistika? Statistika { get; set; }
    }
}
