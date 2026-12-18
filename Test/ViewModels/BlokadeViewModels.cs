using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Nova blokada iz obrazca ali REST API-ja (US-26).
    public class BlokadaPodatki : IValidatableObject
    {
        [Required(ErrorMessage = "Začetek blokade je obvezen.")]
        [Display(Name = "Od")]
        public DateTime? Zacetek { get; set; }

        [Required(ErrorMessage = "Konec blokade je obvezen.")]
        [Display(Name = "Do")]
        public DateTime? Konec { get; set; }

        [Required(ErrorMessage = "Razlog blokade je obvezen.")]
        [StringLength(200, ErrorMessage = "Razlog je lahko dolg največ 200 znakov.")]
        [Display(Name = "Razlog")]
        public string Razlog { get; set; } = string.Empty;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Zacetek.HasValue && Konec.HasValue && Konec <= Zacetek)
            {
                yield return new ValidationResult("Konec blokade mora biti za začetkom.", [nameof(Konec)]);
            }
        }
    }

    // Blokada, kot jo vrača REST API.
    public record BlokadaDto(int Id, int ProstorId, DateTime Zacetek, DateTime Konec, string Razlog)
    {
        public static BlokadaDto Iz(BlokadaTermina b) => new(b.Id, b.SportniProstorId, b.Zacetek, b.Konec, b.Razlog);
    }

    // Stran z blokadami enega prostora.
    public class BlokadeProstoraViewModel
    {
        public required SportniProstor Prostor { get; init; }

        public required IReadOnlyList<BlokadaTermina> Blokade { get; init; }

        public BlokadaPodatki Nova { get; set; } = new();
    }
}
