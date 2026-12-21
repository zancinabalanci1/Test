using System.ComponentModel.DataAnnotations;

namespace Test.ViewModels
{
    // Iskanje po revizijski sledi (US-41).
    public class DnevnikFilter : IValidatableObject
    {
        public const int NaStran = 50;

        // Išče po uporabniku, akciji in poti.
        [StringLength(100)]
        [Display(Name = "Iskanje")]
        public string? Iskanje { get; set; }

        [Display(Name = "Od")]
        public DateOnly? Od { get; set; }

        [Display(Name = "Do")]
        public DateOnly? Do { get; set; }

        [Display(Name = "Samo neuspešni")]
        public bool SamoNeuspesni { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Stran mora biti vsaj 1.")]
        public int Stran { get; set; } = 1;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            Od is DateOnly od && Do is DateOnly doo && doo < od
                ? [new ValidationResult("Končni datum mora biti enak ali poznejši od začetnega.", [nameof(Do)])]
                : [];
    }

    public record ZapisDnevnikaDto(int Id, DateTime Cas, string? UporabnikId, string Uporabnik, string Metoda, string Pot, string Akcija, int Status, bool Uspesno);

    public record StranDnevnika(IReadOnlyList<ZapisDnevnikaDto> Zapisi, int Skupaj, int Stran, int Strani);

    public class DnevnikViewModel
    {
        public DnevnikFilter Filter { get; init; } = new();

        public StranDnevnika? Rezultat { get; init; }
    }
}
