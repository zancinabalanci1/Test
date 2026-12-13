using System.ComponentModel.DataAnnotations;
using Test.Models;

namespace Test.ViewModels
{
    /// <summary>
    /// Športni prostor, kot ga vrača REST API (brez rezervacij in podatkov o upravljalcu).
    /// </summary>
    public record ProstorDto(
        int Id,
        string Naziv,
        string? Opis,
        string Naslov,
        string Mesto,
        TipProstora Tip,
        string TipOpis,
        int Kapaciteta,
        decimal CenaNaUro,
        TimeOnly DelovniCasOd,
        TimeOnly DelovniCasDo,
        int NajdaljseTrajanjeUr,
        string? SlikaUrl,
        bool Aktiven)
    {
        public static ProstorDto Iz(SportniProstor p) => new(
            p.Id, p.Naziv, p.Opis, p.Naslov, p.Mesto, p.Tip, p.Tip.PrikaznoIme(), p.Kapaciteta, p.CenaNaUro,
            p.DelovniCasOd, p.DelovniCasDo, p.NajdaljseTrajanjeUr, p.SlikaUrl, p.Aktiven);
    }

    /// <summary>
    /// Telo zahtevka POST /api/racun/prijava.
    /// </summary>
    public class PrijavaApiZahteva
    {
        [Required(ErrorMessage = "E-poštni naslov je obvezen.")]
        [EmailAddress(ErrorMessage = "Vnesite veljaven e-poštni naslov.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Geslo je obvezno.")]
        public string Geslo { get; set; } = string.Empty;
    }

    /// <summary>
    /// Odgovor na uspešno prijavo.
    /// </summary>
    public record PrijavaApiOdgovor(string Sporocilo, string Email);

    /// <summary>
    /// Trenutno prijavljeni uporabnik (GET /api/racun/jaz).
    /// </summary>
    public record UporabnikDto(string Email, string Ime, string Priimek, IReadOnlyList<string> Vloge);
}
