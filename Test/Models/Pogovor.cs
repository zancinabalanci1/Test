using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    // Pogovor med uporabnikom in upravljalcem športnega prostora (US-35).
    public class Pogovor
    {
        public int Id { get; set; }

        public int SportniProstorId { get; set; }

        public SportniProstor? SportniProstor { get; set; }

        // Uporabnik, ki je pogovor začel.
        [Required]
        public string UporabnikId { get; set; } = string.Empty;

        // Upravljalec prostora ob začetku pogovora.
        [Required]
        public string UpravljalecId { get; set; } = string.Empty;

        public DateTime Zacet { get; set; }

        // Čas zadnjega sporočila; po njem so pogovori razvrščeni.
        public DateTime ZadnjaAktivnost { get; set; }

        public List<SporociloPogovora> Sporocila { get; set; } = [];

        public bool JeUdelezenec(string uporabnikId) => UporabnikId == uporabnikId || UpravljalecId == uporabnikId;
    }

    // Besedilno sporočilo v pogovoru; zgodovina se hrani v bazi (US-35).
    public class SporociloPogovora
    {
        public const int NajvecZnakov = 1000;

        public int Id { get; set; }

        public int PogovorId { get; set; }

        public Pogovor? Pogovor { get; set; }

        [Required]
        public string PosiljateljId { get; set; } = string.Empty;

        [Required]
        [StringLength(NajvecZnakov)]
        public string Besedilo { get; set; } = string.Empty;

        public DateTime Poslano { get; set; }

        // Kdaj je prejemnik sporočilo prebral.
        public DateTime? Prebrano { get; set; }
    }
}
