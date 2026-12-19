using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    public enum VrstaPrijave
    {
        [Display(Name = "Neustrezno mnenje")]
        Ocena,

        [Display(Name = "Neustrezen uporabnik")]
        Uporabnik
    }

    public enum RazlogPrijave
    {
        [Display(Name = "Žaljiva ali sovražna vsebina")]
        Zaljivo,

        [Display(Name = "Neresnična ali zavajajoča vsebina")]
        Zavajajoce,

        [Display(Name = "Oglaševanje ali neželena vsebina")]
        Oglasevanje,

        [Display(Name = "Nadlegovanje drugih uporabnikov")]
        Nadlegovanje,

        [Display(Name = "Drugo")]
        Drugo
    }

    public enum StatusPrijave
    {
        [Display(Name = "V obravnavi")]
        Odprta,

        [Display(Name = "Ukrep izveden")]
        Resena,

        [Display(Name = "Zavrnjena")]
        Zavrnjena
    }

    // Prijava neustreznega mnenja ali uporabnika administratorju (US-38).
    public class PrijavaVsebine
    {
        public int Id { get; set; }

        [Required]
        public string PrijaviteljId { get; set; } = string.Empty;

        public VrstaPrijave Vrsta { get; set; }

        // Prijavljeno mnenje (null, ko je odstranjeno).
        public int? OcenaId { get; set; }

        public Ocena? Ocena { get; set; }

        // Avtor prijavljenega mnenja.
        [Required]
        public string PrijavljenUporabnikId { get; set; } = string.Empty;

        // Posnetek ob prijavi, da administrator vidi vsebino tudi po odstranitvi.
        [StringLength(100)]
        public string Prijavljen { get; set; } = string.Empty;

        [StringLength(1100)]
        public string Vsebina { get; set; } = string.Empty;

        [StringLength(100)]
        public string Prostor { get; set; } = string.Empty;

        public RazlogPrijave Razlog { get; set; }

        [StringLength(500)]
        public string? Opis { get; set; }

        public DateTime Oddano { get; set; }

        public StatusPrijave Status { get; set; } = StatusPrijave.Odprta;

        public string? ObravnavalId { get; set; }

        public DateTime? Obravnavano { get; set; }

        [StringLength(500)]
        public string? Odlocitev { get; set; }
    }
}
