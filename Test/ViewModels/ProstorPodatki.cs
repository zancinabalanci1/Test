using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Podatki športnega prostora, ki jih vnese upravljalec – na spletnem obrazcu
    /// in kot JSON telo v REST API-ju (US-20 dodajanje, US-21 urejanje).
    /// </summary>
    public class ProstorPodatki : IValidatableObject
    {
        [Required(ErrorMessage = "Naziv je obvezen.")]
        [StringLength(100, ErrorMessage = "Naziv je lahko dolg največ 100 znakov.")]
        [Display(Name = "Naziv")]
        public string Naziv { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Opis je lahko dolg največ 1000 znakov.")]
        [Display(Name = "Opis")]
        public string? Opis { get; set; }

        [Required(ErrorMessage = "Naslov je obvezen.")]
        [StringLength(200, ErrorMessage = "Naslov je lahko dolg največ 200 znakov.")]
        [Display(Name = "Naslov")]
        public string Naslov { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mesto je obvezno.")]
        [StringLength(100, ErrorMessage = "Mesto je lahko dolgo največ 100 znakov.")]
        [Display(Name = "Mesto")]
        public string Mesto { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vrsta prostora je obvezna.")]
        [EnumDataType(typeof(TipProstora), ErrorMessage = "Neznana vrsta prostora.")]
        [Display(Name = "Vrsta prostora")]
        public TipProstora? Tip { get; set; }

        [Range(1, 10000, ErrorMessage = "Kapaciteta mora biti med 1 in 10000 oseb.")]
        [Display(Name = "Kapaciteta (oseb)")]
        public int Kapaciteta { get; set; }

        [Range(0, 1000, ErrorMessage = "Cena mora biti med 0 in 1000 € na uro.")]
        [Display(Name = "Cena na uro (€)")]
        public decimal CenaNaUro { get; set; }

        [Display(Name = "Odprto od")]
        public TimeOnly DelovniCasOd { get; set; } = new(8, 0);

        [Display(Name = "Odprto do")]
        public TimeOnly DelovniCasDo { get; set; } = new(22, 0);

        [Range(1, 12, ErrorMessage = "Najdaljše trajanje rezervacije mora biti med 1 in 12 ur.")]
        [Display(Name = "Najdaljše trajanje rezervacije (ure)")]
        public int NajdaljseTrajanjeUr { get; set; } = 2;

        [Url(ErrorMessage = "Vnesite veljaven spletni naslov slike (npr. https://...).")]
        [StringLength(500, ErrorMessage = "Naslov slike je lahko dolg največ 500 znakov.")]
        [Display(Name = "Slika (URL)")]
        public string? SlikaUrl { get; set; }

        /// <summary>
        /// Neaktiven prostor ostane v sistemu, a se ne prikazuje v iskanju.
        /// </summary>
        [Display(Name = "Prostor je na voljo za rezervacije")]
        public bool Aktiven { get; set; } = true;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (DelovniCasDo <= DelovniCasOd)
            {
                yield return new ValidationResult(
                    "Konec delovnega časa mora biti po začetku.", [nameof(DelovniCasDo)]);
            }
        }

        public static ProstorPodatki Iz(SportniProstor prostor) => new()
        {
            Naziv = prostor.Naziv,
            Opis = prostor.Opis,
            Naslov = prostor.Naslov,
            Mesto = prostor.Mesto,
            Tip = prostor.Tip,
            Kapaciteta = prostor.Kapaciteta,
            CenaNaUro = prostor.CenaNaUro,
            DelovniCasOd = prostor.DelovniCasOd,
            DelovniCasDo = prostor.DelovniCasDo,
            NajdaljseTrajanjeUr = prostor.NajdaljseTrajanjeUr,
            SlikaUrl = prostor.SlikaUrl,
            Aktiven = prostor.Aktiven
        };

        /// <summary>
        /// Prepiše vnesene podatke na prostor (besedila brez odvečnih presledkov, prazna polja kot null).
        /// </summary>
        public void Prenesi(SportniProstor prostor)
        {
            prostor.Naziv = Naziv.Trim();
            prostor.Opis = Prazno(Opis);
            prostor.Naslov = Naslov.Trim();
            prostor.Mesto = Mesto.Trim();
            prostor.Tip = Tip.GetValueOrDefault();
            prostor.Kapaciteta = Kapaciteta;
            prostor.CenaNaUro = CenaNaUro;
            prostor.DelovniCasOd = DelovniCasOd;
            prostor.DelovniCasDo = DelovniCasDo;
            prostor.NajdaljseTrajanjeUr = NajdaljseTrajanjeUr;
            prostor.SlikaUrl = Prazno(SlikaUrl);
            prostor.Aktiven = Aktiven;
        }

        private static string? Prazno(string? besedilo) =>
            string.IsNullOrWhiteSpace(besedilo) ? null : besedilo.Trim();
    }
}
