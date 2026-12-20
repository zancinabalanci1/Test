using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    // Besedilo novega sporočila v pogovoru (US-35).
    public class SporociloPodatki
    {
        [Required(ErrorMessage = "Vnesite besedilo sporočila.")]
        [StringLength(SporociloPogovora.NajvecZnakov, ErrorMessage = "Sporočilo je lahko dolgo največ 1000 znakov.")]
        [Display(Name = "Sporočilo")]
        public string? Besedilo { get; set; }
    }

    // Začetek pogovora z upravljalcem prostora s prvim sporočilom.
    public class ZacetekPogovora : SporociloPodatki
    {
        [Required(ErrorMessage = "Izberite športni prostor.")]
        [Display(Name = "Športni prostor")]
        public int? ProstorId { get; set; }
    }

    public record SporociloPogovoraDto(int Id, string Posiljatelj, bool Moje, string Besedilo, DateTime Poslano, bool Prebrano);

    public record PogovorVrstica(
        int Id, int ProstorId, string Prostor, string Sogovornik, bool SemUpravljalec, string ZadnjeSporocilo, DateTime ZadnjaAktivnost, int Neprebranih);

    public record PogovorPodrobno(int Id, int ProstorId, string Prostor, string Sogovornik, bool SemUpravljalec, IReadOnlyList<SporociloPogovoraDto> Sporocila);

    public record NeprebranaSporocila(int Neprebranih);

    public class PogovorViewModel
    {
        public required PogovorPodrobno Pogovor { get; init; }

        public SporociloPodatki Sporocilo { get; init; } = new();
    }
}
