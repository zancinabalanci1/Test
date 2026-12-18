using System.ComponentModel.DataAnnotations;
using Test.Models;
using Test.Services;

namespace Test.ViewModels
{
    // Podatki kartice za spletno plačilo (US-29); po plačilu jih zavržemo.
    public class PlaciloZahteva : IValidatableObject
    {
        [Range(1, int.MaxValue, ErrorMessage = "Izberite rezervacijo.")]
        public int RezervacijaId { get; set; }

        [Required(ErrorMessage = "Številka kartice je obvezna.")]
        [Display(Name = "Številka kartice")]
        public string StevilkaKartice { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ime imetnika kartice je obvezno.")]
        [StringLength(100, ErrorMessage = "Ime imetnika je lahko dolgo največ 100 znakov.")]
        [Display(Name = "Imetnik kartice")]
        public string Imetnik { get; set; } = string.Empty;

        [Required(ErrorMessage = "Veljavnost kartice je obvezna.")]
        [RegularExpression(@"^(0[1-9]|1[0-2])/\d{2}$", ErrorMessage = "Veljavnost vnesite v obliki MM/LL.")]
        [Display(Name = "Velja do (MM/LL)")]
        public string Veljavnost { get; set; } = string.Empty;

        [Required(ErrorMessage = "Varnostna koda je obvezna.")]
        [RegularExpression(@"^\d{3}$", ErrorMessage = "Varnostna koda (CVC) ima 3 števke.")]
        [Display(Name = "CVC")]
        public string Cvc { get; set; } = string.Empty;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            !string.IsNullOrWhiteSpace(StevilkaKartice) && !SimuliranPlacilniPrehod.JeVeljavna(StevilkaKartice)
                ? [new ValidationResult("Številka kartice ni veljavna.", [nameof(StevilkaKartice)])]
                : [];
    }

    // Plačilo, kot ga vrača REST API (brez podatkov kartice razen zadnjih 4 števk).
    public record PlaciloDto(
        int Id, int? RezervacijaId, decimal Znesek, StatusPlacila Status, string StatusOpis,
        string Kartica, string Referenca, string? Napaka, DateTime Ustvarjeno)
    {
        public static PlaciloDto Iz(Placilo p) =>
            new(p.Id, p.RezervacijaId, p.Znesek, p.Status, p.Status.Opis(), p.Kartica, p.Referenca, p.Napaka, p.Ustvarjeno);
    }

    // Stran za plačilo rezervacije.
    public class PlaciloViewModel
    {
        public required Rezervacija Rezervacija { get; init; }

        public PlaciloZahteva Zahteva { get; set; } = new();
    }
}
