using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    
    public class Rezervacija
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

       
        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        [Display(Name = "Začetek")]
        public DateTime Zacetek { get; set; }

        [Display(Name = "Konec")]
        public DateTime Konec { get; set; }

        [Display(Name = "Status")]
        public StatusRezervacije Status { get; set; } = StatusRezervacije.NeObdelana;

        [Display(Name = "Ustvarjeno")]
        public DateTime Ustvarjeno { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Kdaj je upravljalec rezervacijo potrdil ali zavrnil (US-24).
        /// </summary>
        [Display(Name = "Obdelano")]
        public DateTime? Obdelano { get; set; }

        /// <summary>
        /// Razlog, ki ga upravljalec lahko navede ob zavrnitvi (US-24).
        /// </summary>
        [StringLength(300)]
        [Display(Name = "Razlog zavrnitve")]
        public string? RazlogZavrnitve { get; set; }

        /// <summary>
        /// Ali je uporabnik že videl obvestilo o odločitvi upravljalca (US-10, US-24).
        /// </summary>
        public bool ObvestiloPrebrano { get; set; } = true;
    }
}
