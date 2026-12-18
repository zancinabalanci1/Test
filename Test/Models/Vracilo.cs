using System.ComponentModel.DataAnnotations;

namespace Test.Models
{
    public enum StatusVracila
    {
        Izvedeno = 0,
        Neuspesno = 1
    }

    // Vračilo denarja za plačilo preklicane ali zavrnjene rezervacije (US-31).
    public class Vracilo
    {
        public int Id { get; set; }

        public int PlaciloId { get; set; }

        public Placilo? Placilo { get; set; }

        public decimal Znesek { get; set; }

        public StatusVracila Status { get; set; }

        // Uporabljeno pravilo, npr. "100 % – preklic vsaj 24 ur pred začetkom".
        [Required]
        [StringLength(200)]
        public string Pravilo { get; set; } = string.Empty;

        // Razlog neuspešnega vračila.
        [StringLength(200)]
        public string? Napaka { get; set; }

        // Upravljalec ali administrator, ki je izvedel vračilo.
        [Required]
        public string IzvedelId { get; set; } = string.Empty;

        // Lokalni (slovenski) čas vračila.
        public DateTime Ustvarjeno { get; set; }
    }

    public static class StatusVracilaExtensions
    {
        public static string Opis(this StatusVracila status) =>
            status == StatusVracila.Izvedeno ? "Izvedeno" : "Neuspešno";
    }
}
