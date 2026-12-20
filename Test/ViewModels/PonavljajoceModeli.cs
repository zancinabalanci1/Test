using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Ponavljajoča se (sezonska) rezervacija: isti dan v tednu in ura v izbranem obdobju (US-13).
    public class SerijaPodatki : IValidatableObject
    {
        public const int NajvecTerminov = 26;

        [Required(ErrorMessage = "Izberite športni prostor.")]
        public int? ProstorId { get; set; }

        [Required(ErrorMessage = "Izberite dan v tednu.")]
        [Display(Name = "Dan v tednu")]
        public DneviTedna? Dan { get; set; }

        [Range(0, 23, ErrorMessage = "Ura mora biti med 0 in 23.")]
        [Display(Name = "Ura začetka")]
        public int Ura { get; set; } = 18;

        [Range(1, 12, ErrorMessage = "Trajanje mora biti med 1 in 12 ur.")]
        [Display(Name = "Trajanje (ure)")]
        public int TrajanjeUr { get; set; } = 1;

        [Required(ErrorMessage = "Izberite začetni datum.")]
        [Display(Name = "Od")]
        public DateOnly? Od { get; set; }

        [Required(ErrorMessage = "Izberite končni datum.")]
        [Display(Name = "Do")]
        public DateOnly? Do { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var napake = new List<ValidationResult>();
            if (Dan is DneviTedna dan && !Urnik.JeEnDan(dan))
            {
                napake.Add(new ValidationResult("Izberite en dan v tednu.", [nameof(Dan)]));
            }

            if (Od is DateOnly od && Do is DateOnly doo && doo < od)
            {
                napake.Add(new ValidationResult("Končni datum mora biti enak ali poznejši od začetnega.", [nameof(Do)]));
            }

            return napake;
        }

        // Vsi začetki terminov izbranega dne v obdobju.
        public IReadOnlyList<DateTime> Zacetki()
        {
            var zacetki = new List<DateTime>();
            for (var d = Od!.Value; d <= Do!.Value; d = d.AddDays(1))
            {
                if (Urnik.Dan(d.DayOfWeek) == Dan)
                {
                    zacetki.Add(d.ToDateTime(new TimeOnly(Ura, 0)));
                }
            }

            return zacetki;
        }
    }

    public record TerminSerije(DateTime Zacetek, DateTime Konec, bool Prost, string? Razlog, decimal Cena);

    public record PredogledSerije(int ProstorId, string Prostor, IReadOnlyList<TerminSerije> Termini)
    {
        public int Prostih => Termini.Count(t => t.Prost);

        public int Zasedenih => Termini.Count - Prostih;

        public decimal SkupnaCena => Termini.Where(t => t.Prost).Sum(t => t.Cena);
    }

    public record SerijaDto(string Serija, IReadOnlyList<int> Rezervacije, IReadOnlyList<TerminSerije> Preskoceni, decimal SkupnaCena);

    public class PonavljajoceViewModel
    {
        public SportniProstor Prostor { get; set; } = null!;

        public SerijaPodatki Serija { get; set; } = new();

        public PredogledSerije? Predogled { get; set; }
    }
}
