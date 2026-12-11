using System.ComponentModel.DataAnnotations;
using Test.Services;

namespace Test.ViewModels
{
    /// <summary>
    /// Obrazec za registracijo (US-01).
    /// </summary>
    public class RegistracijaViewModel
    {
        [Required(ErrorMessage = "Ime je obvezno.")]
        [StringLength(50, ErrorMessage = "Ime je lahko dolgo največ 50 znakov.")]
        [Display(Name = "Ime")]
        public string Ime { get; set; } = string.Empty;

        [Required(ErrorMessage = "Priimek je obvezen.")]
        [StringLength(50, ErrorMessage = "Priimek je lahko dolg največ 50 znakov.")]
        [Display(Name = "Priimek")]
        public string Priimek { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-poštni naslov je obvezen.")]
        [EmailAddress(ErrorMessage = "Vnesite veljaven e-poštni naslov.")]
        [Display(Name = "E-pošta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Geslo je obvezno.")]
        [StringLength(100, MinimumLength = IdentitetaNastavitve.NajkrajseGeslo,
            ErrorMessage = "Geslo mora imeti vsaj {2} znakov.")]
        [DataType(DataType.Password)]
        [Display(Name = "Geslo")]
        public string Geslo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ponovite geslo.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Geslo), ErrorMessage = "Gesli se ne ujemata.")]
        [Display(Name = "Ponovite geslo")]
        public string PotrditevGesla { get; set; } = string.Empty;

        public string? ReturnUrl { get; set; }
    }

    /// <summary>
    /// Obrazec za prijavo (US-02).
    /// </summary>
    public class PrijavaViewModel
    {
        [Required(ErrorMessage = "E-poštni naslov je obvezen.")]
        [EmailAddress(ErrorMessage = "Vnesite veljaven e-poštni naslov.")]
        [Display(Name = "E-pošta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Geslo je obvezno.")]
        [DataType(DataType.Password)]
        [Display(Name = "Geslo")]
        public string Geslo { get; set; } = string.Empty;

        [Display(Name = "Zapomni si me")]
        public bool ZapomniSi { get; set; }

        public string? ReturnUrl { get; set; }
    }

    /// <summary>
    /// Osebni podatki uporabnika (US-04).
    /// </summary>
    public class ProfilViewModel
    {
        [Display(Name = "E-pošta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ime je obvezno.")]
        [StringLength(50, ErrorMessage = "Ime je lahko dolgo največ 50 znakov.")]
        [Display(Name = "Ime")]
        public string Ime { get; set; } = string.Empty;

        [Required(ErrorMessage = "Priimek je obvezen.")]
        [StringLength(50, ErrorMessage = "Priimek je lahko dolg največ 50 znakov.")]
        [Display(Name = "Priimek")]
        public string Priimek { get; set; } = string.Empty;

        [Phone(ErrorMessage = "Vnesite veljavno telefonsko številko.")]
        [StringLength(20, ErrorMessage = "Telefonska številka je predolga.")]
        [Display(Name = "Telefon")]
        public string? Telefon { get; set; }

        [Display(Name = "Vloge")]
        public IReadOnlyList<string> VlogeUporabnika { get; set; } = [];

        [Display(Name = "Član od")]
        public DateTime Ustvarjen { get; set; }
    }
}
