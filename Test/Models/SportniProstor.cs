using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Test.Models
{
    // Športni prostor, ki ga je mogoče rezervirati.
    public class SportniProstor
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Naziv je obvezen.")]
        [StringLength(100)]
        [Display(Name = "Naziv")]
        public string Naziv { get; set; } = string.Empty;

        [StringLength(1000)]
        [Display(Name = "Opis")]
        public string? Opis { get; set; }

        [Required(ErrorMessage = "Naslov je obvezen.")]
        [StringLength(200)]
        [Display(Name = "Naslov")]
        public string Naslov { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mesto je obvezno.")]
        [StringLength(100)]
        [Display(Name = "Mesto")]
        public string Mesto { get; set; } = string.Empty;

        [Display(Name = "Vrsta prostora")]
        public TipProstora Tip { get; set; }

        [Range(1, 10000, ErrorMessage = "Kapaciteta mora biti med 1 in 10000.")]
        [Display(Name = "Kapaciteta (oseb)")]
        public int Kapaciteta { get; set; }

        [Range(0, 1000, ErrorMessage = "Cena mora biti med 0 in 1000 €.")]
        [DataType(DataType.Currency)]
        [Display(Name = "Cena na uro (€)")]
        public decimal CenaNaUro { get; set; }

        [Display(Name = "Odprto od")]
        public TimeOnly DelovniCasOd { get; set; } = new(8, 0);

        [Display(Name = "Odprto do")]
        public TimeOnly DelovniCasDo { get; set; } = new(22, 0);

        // Najdaljše trajanje rezervacije v urah (US-19).
        [Range(1, 12, ErrorMessage = "Najdaljše trajanje mora biti med 1 in 12 ur.")]
        [Display(Name = "Najdaljše trajanje rezervacije (ure)")]
        public int NajdaljseTrajanjeUr { get; set; } = 2;

        [Url]
        [StringLength(500)]
        [Display(Name = "Slika (URL)")]
        public string? SlikaUrl { get; set; }

        // Neaktivni prostori se ne prikazujejo v iskanju.
        [Display(Name = "Aktiven")]
        public bool Aktiven { get; set; } = true;

        // Pravila uporabe, ki jih uporabnik prejme ob rezervaciji (US-36).
        [StringLength(2000)]
        [Display(Name = "Pravila uporabe")]
        public string? PravilaUporabe { get; set; }

        // Pomembne informacije za prihod, npr. vhod, parkiranje, kontakt (US-36).
        [StringLength(1000)]
        [Display(Name = "Pomembne informacije")]
        public string? PomembneInformacije { get; set; }

        public DateTime? PravilaPosodobljena { get; set; }

        // Id upravljalca prostora.
        public string? UpravljalecId { get; set; }

        public ICollection<Rezervacija> Rezervacije { get; set; } = new List<Rezervacija>();

        // Dnevi z drugačnim delovnim časom ali zaprti dnevi (US-22).
        public List<DelovniDan> DelovniDnevi { get; set; } = [];

        // Cene za izbrane dni in ure; sicer velja CenaNaUro (US-22).
        public List<CenovnoObdobje> Ceniki { get; set; } = [];

        // Delovni čas v berljivi obliki, npr. "08:00 – 22:00".
        public string DelovniCasOpis =>
            DelovniCasOd.ToString("HH:mm", CultureInfo.InvariantCulture) + " – " +
            DelovniCasDo.ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}
