using System.ComponentModel.DataAnnotations;
using Test.Models;
using Test.Services;

namespace Test.ViewModels
{
    /// <summary>
    /// Rezervacija, kot jo vrača REST API.
    /// </summary>
    public record RezervacijaDto(
        int Id,
        int ProstorId,
        string Prostor,
        DateTime Zacetek,
        DateTime Konec,
        StatusRezervacije Status,
        string StatusOpis,
        string? RazlogZavrnitve)
    {
        public static RezervacijaDto Iz(Rezervacija r) => new(
            r.Id, r.SportniProstorId, r.SportniProstor?.Naziv ?? string.Empty, r.Zacetek, r.Konec,
            r.Status, r.Status.Opis(), r.RazlogZavrnitve);
    }

    /// <summary>
    /// Rezervacije prijavljenega uporabnika (GET /api/rezervacije/moje).
    /// </summary>
    public record MojeRezervacijeDto(IReadOnlyList<RezervacijaDto> Prihajajoce, IReadOnlyList<RezervacijaDto> Zgodovina);

    /// <summary>
    /// Telo zahtevka POST /api/rezervacije.
    /// </summary>
    public class NovaRezervacijaZahteva
    {
        [Range(1, int.MaxValue, ErrorMessage = "Izberite športni prostor.")]
        public int ProstorId { get; set; }

        [Required(ErrorMessage = "Začetek termina je obvezen.")]
        public DateTime? Zacetek { get; set; }

        [Range(1, 12, ErrorMessage = "Trajanje mora biti med 1 in 12 ur.")]
        public int TrajanjeUr { get; set; } = 1;
    }

    /// <summary>
    /// Telo zahtevka PUT /api/rezervacije/{id}/zavrnitev (razlog je neobvezen).
    /// </summary>
    public class ZavrnitevZahteva
    {
        [StringLength(UpravljanjeRezervacijService.NajdaljsiRazlog,
            ErrorMessage = "Razlog zavrnitve je lahko dolg največ 300 znakov.")]
        public string? Razlog { get; set; }
    }

    public record SporociloDto(string Sporocilo);
}
