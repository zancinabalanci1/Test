using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Delovni čas enega dneva iz obrazca ali API-ja (US-22).
    public class DelovniDanPodatki : IValidatableObject
    {
        [Required(ErrorMessage = "Dan je obvezen.")]
        public DneviTedna? Dan { get; set; }

        public bool Zaprto { get; set; }

        public TimeOnly? Od { get; set; }

        public TimeOnly? Do { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var napake = new List<ValidationResult>();
            if (Dan is DneviTedna dan && !Urnik.JeEnDan(dan))
            {
                napake.Add(new ValidationResult("Izberite en dan v tednu.", [nameof(Dan)]));
            }

            if (!Zaprto && (Od is not TimeOnly od || Do is not TimeOnly doo || doo <= od))
            {
                napake.Add(new ValidationResult("Za odprt dan vnesite začetek in konec, konec mora biti po začetku.", [nameof(Do)]));
            }

            return napake;
        }

        public static DelovniDanPodatki Iz(SportniProstor prostor, DneviTedna dan)
        {
            var poseben = prostor.DelovniDnevi.FirstOrDefault(d => d.Dan == dan);
            return poseben is null
                ? new() { Dan = dan, Od = prostor.DelovniCasOd, Do = prostor.DelovniCasDo }
                : new() { Dan = dan, Zaprto = poseben.Zaprto, Od = poseben.Od, Do = poseben.Do };
        }
    }

    // Tedenski urnik; dnevi, ki jih ni na seznamu, imajo privzeti delovni čas (US-22).
    public class UrnikPodatki
    {
        public List<DelovniDanPodatki> Dnevi { get; set; } = [];

        public static UrnikPodatki Iz(SportniProstor prostor) =>
            new() { Dnevi = Urnik.Teden.Select(d => DelovniDanPodatki.Iz(prostor, d)).ToList() };
    }

    // Cena za izbrane dni in ure (US-22).
    public class CenovnoObdobjePodatki : IValidatableObject
    {
        [Required(ErrorMessage = "Izberite dneve.")]
        [Display(Name = "Dnevi")]
        public DneviTedna? Dnevi { get; set; }

        [Required(ErrorMessage = "Začetek je obvezen.")]
        [Display(Name = "Od")]
        public TimeOnly? Od { get; set; }

        [Required(ErrorMessage = "Konec je obvezen.")]
        [Display(Name = "Do")]
        public TimeOnly? Do { get; set; }

        [Range(0, 1000, ErrorMessage = "Cena mora biti med 0 in 1000 € na uro.")]
        [Display(Name = "Cena na uro (€)")]
        public decimal CenaNaUro { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var napake = new List<ValidationResult>();
            if (Dnevi is DneviTedna dnevi && (dnevi == DneviTedna.Noben || (dnevi & ~DneviTedna.VsiDnevi) != 0))
            {
                napake.Add(new ValidationResult("Izberite vsaj en dan v tednu.", [nameof(Dnevi)]));
            }

            if (Od is TimeOnly od && Do is TimeOnly doo && doo <= od)
            {
                napake.Add(new ValidationResult("Konec mora biti po začetku.", [nameof(Do)]));
            }

            return napake;
        }

        public static CenovnoObdobjePodatki Iz(CenovnoObdobje c) =>
            new() { Dnevi = c.Dnevi, Od = c.Od, Do = c.Do, CenaNaUro = c.CenaNaUro };
    }

    public record DelovniDanDto(DneviTedna Dan, string DanOpis, bool Zaprto, TimeOnly? Od, TimeOnly? Do);

    public record CenovnoObdobjeDto(int Id, DneviTedna Dnevi, string DneviOpis, TimeOnly Od, TimeOnly Do, decimal CenaNaUro)
    {
        public static CenovnoObdobjeDto Iz(CenovnoObdobje c) =>
            new(c.Id, c.Dnevi, Urnik.Opis(c.Dnevi), c.Od, c.Do, c.CenaNaUro);
    }

    // Urnik in cenik prostora (GET /api/prostori/{id}/urnik).
    public record UrnikDto(int ProstorId, decimal OsnovnaCenaNaUro, IReadOnlyList<DelovniDanDto> Urnik, IReadOnlyList<CenovnoObdobjeDto> Cenik)
    {
        public static UrnikDto Iz(SportniProstor p) => new(
            p.Id,
            p.CenaNaUro,
            Models.Urnik.Teden.Select(d =>
            {
                var podatki = DelovniDanPodatki.Iz(p, d);
                return new DelovniDanDto(d, Models.Urnik.Ime(d), podatki.Zaprto,
                    podatki.Zaprto ? null : podatki.Od, podatki.Zaprto ? null : podatki.Do);
            }).ToList(),
            p.Ceniki.OrderBy(c => c.Od).ThenBy(c => c.Id).Select(CenovnoObdobjeDto.Iz).ToList());
    }

    // Stran z urnikom in cenikom za upravljalca.
    public class UrnikViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public UrnikPodatki Urnik { get; set; } = new();

        public CenovnoObdobjePodatki NovaCena { get; set; } = new() { Dnevi = DneviTedna.Vikend };
    }
}
