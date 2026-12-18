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

        // Skupna cena ob oddaji; ostane enaka do plačila, tudi če se cenik spremeni (US-30).
        [Display(Name = "Cena")]
        public decimal Cena { get; set; }

        [Display(Name = "Ustvarjeno")]
        public DateTime Ustvarjeno { get; set; } = DateTime.UtcNow;

        // Kdaj je upravljalec rezervacijo potrdil ali zavrnil (US-24).
        [Display(Name = "Obdelano")]
        public DateTime? Obdelano { get; set; }

        // Razlog, ki ga upravljalec lahko navede ob zavrnitvi (US-24).
        [StringLength(300)]
        [Display(Name = "Razlog zavrnitve")]
        public string? RazlogZavrnitve { get; set; }

        // Kdaj je uporabnik rezervacijo preklical (za pravila vračila, US-31).
        [Display(Name = "Preklicano")]
        public DateTime? Preklicano { get; set; }

        // Ali je uporabnik že videl obvestilo o odločitvi upravljalca (US-10, US-24).
        public bool ObvestiloPrebrano { get; set; } = true;
    }
}
