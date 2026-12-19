using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Prijava mnenja ali njegovega avtorja (US-38).
    public class PrijavaPodatki : IValidatableObject
    {
        [Required(ErrorMessage = "Izberite, kaj prijavljate.")]
        [EnumDataType(typeof(VrstaPrijave), ErrorMessage = "Neznana vrsta prijave.")]
        public VrstaPrijave? Vrsta { get; set; }

        [Required(ErrorMessage = "Manjka prijavljeno mnenje.")]
        public int? OcenaId { get; set; }

        [Required(ErrorMessage = "Izberite razlog prijave.")]
        [EnumDataType(typeof(RazlogPrijave), ErrorMessage = "Neznan razlog prijave.")]
        public RazlogPrijave? Razlog { get; set; }

        [StringLength(500, ErrorMessage = "Opis je lahko dolg največ 500 znakov.")]
        public string? Opis { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            Razlog == RazlogPrijave.Drugo && string.IsNullOrWhiteSpace(Opis)
                ? [new ValidationResult("Pri razlogu »Drugo« na kratko opišite, kaj je narobe.", [nameof(Opis)])]
                : [];
    }

    public enum OdlocitevPrijave
    {
        // Odstrani mnenje oziroma deaktivira prijavljenega uporabnika.
        Odstrani,
        Zavrni
    }

    public class ResitevPodatki
    {
        [Required(ErrorMessage = "Izberite odločitev.")]
        [EnumDataType(typeof(OdlocitevPrijave), ErrorMessage = "Neznana odločitev.")]
        public OdlocitevPrijave? Odlocitev { get; set; }

        [StringLength(500, ErrorMessage = "Opomba je lahko dolga največ 500 znakov.")]
        public string? Opomba { get; set; }
    }

    public record PrijavaDto(
        int Id,
        VrstaPrijave Vrsta,
        string VrstaOpis,
        int? OcenaId,
        string Prijavljen,
        string Vsebina,
        string Prostor,
        RazlogPrijave Razlog,
        string RazlogOpis,
        string? Opis,
        DateTime Oddano,
        StatusPrijave Status,
        string StatusOpis,
        string? Odlocitev,
        DateTime? Obravnavano)
    {
        public static PrijavaDto Iz(PrijavaVsebine p) => new(
            p.Id, p.Vrsta, p.Vrsta.PrikaznoIme(), p.OcenaId, p.Prijavljen, p.Vsebina, p.Prostor,
            p.Razlog, p.Razlog.PrikaznoIme(), p.Opis, p.Oddano, p.Status, p.Status.PrikaznoIme(), p.Odlocitev, p.Obravnavano);
    }

    // Prijava s prijaviteljem za administratorjev pregled.
    public record PrijavaVrstica(PrijavaVsebine Prijava, string Prijavitelj);

    public class PrijaveViewModel
    {
        public IReadOnlyList<PrijavaVrstica> Prijave { get; set; } = [];

        public StatusPrijave? Status { get; set; }

        public int Odprte { get; set; }
    }
}
