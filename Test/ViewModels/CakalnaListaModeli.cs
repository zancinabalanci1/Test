using System.ComponentModel.DataAnnotations;

namespace Test.ViewModels
{
    // Prijava na čakalno listo za zaseden termin (US-17).
    public class CakalnaListaPodatki
    {
        [Required(ErrorMessage = "Izberite športni prostor.")]
        public int? ProstorId { get; set; }

        [Required(ErrorMessage = "Izberite termin.")]
        public DateTime? Zacetek { get; set; }

        [Range(1, 12, ErrorMessage = "Trajanje mora biti med 1 in 12 ur.")]
        public int TrajanjeUr { get; set; } = 1;
    }

    // Uporabnikov vnos na čakalni listi z mestom v vrsti.
    public record MestoNaCakalniListi(
        int Id, int ProstorId, string Prostor, DateTime Zacetek, DateTime Konec, int Mesto, int Cakajocih, bool Sproscen, DateTime Prijavljeno);
}
