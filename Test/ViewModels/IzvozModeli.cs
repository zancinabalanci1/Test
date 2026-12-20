using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Izbira podatkov za izvoz rezervacij v Excel (US-27).
    public class IzvozPodatki : IValidatableObject
    {
        // Prazno pomeni vse prostore, ki jih izvajalec upravlja.
        [Display(Name = "Športni prostor")]
        public int? ProstorId { get; set; }

        [Display(Name = "Od")]
        public DateOnly? Od { get; set; }

        [Display(Name = "Do")]
        public DateOnly? Do { get; set; }

        [Display(Name = "Status")]
        public StatusRezervacije? Status { get; set; }

        // E-pošta uporabnika oziroma kontakt zunanje stranke.
        [Display(Name = "Vključi kontaktne podatke uporabnikov")]
        public bool Kontakti { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            Od is DateOnly od && Do is DateOnly doo && doo < od
                ? [new ValidationResult("Končni datum mora biti enak ali poznejši od začetnega.", [nameof(Do)])]
                : [];
    }

    public class IzvozViewModel
    {
        public IReadOnlyList<SportniProstor> Prostori { get; set; } = [];

        public IzvozPodatki Izvoz { get; set; } = new();
    }
}
