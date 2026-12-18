using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    // Nabiralnik poslanih potrdil prijavljenega uporabnika (US-33).
    public interface IEPostaService
    {
        // Sporočila uporabnika, najnovejša najprej.
        Task<IReadOnlyList<EPostnoSporocilo>> SeznamAsync(string uporabnikId);

        // Sporočilo ali null, če ga ni ali je tuje.
        Task<EPostnoSporocilo?> PridobiAsync(int id, string uporabnikId);
    }

    public class EPostaService : IEPostaService
    {
        private readonly ApplicationDbContext _db;

        public EPostaService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<EPostnoSporocilo>> SeznamAsync(string uporabnikId)
        {
            return await _db.EPostnaSporocila
                .AsNoTracking()
                .Where(e => e.UporabnikId == uporabnikId)
                .OrderByDescending(e => e.Poslano)
                .ThenByDescending(e => e.Id)
                .ToListAsync();
        }

        public Task<EPostnoSporocilo?> PridobiAsync(int id, string uporabnikId) =>
            _db.EPostnaSporocila
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == id && e.UporabnikId == uporabnikId);
    }

    // Vsebina potrdil in obvestil po e-pošti (US-33).
    public static class EPostaBesedila
    {
        private static readonly CultureInfo Sl = CultureInfo.InvariantCulture;
        private static readonly string[] ImenaDni = ["nedelja", "ponedeljek", "torek", "sreda", "četrtek", "petek", "sobota"];

        // Pripravi sporočilo lastniku rezervacije; shrani ga klicatelj skupaj z rezervacijo.
        public static async Task DodajAsync(ApplicationDbContext db, Rezervacija r, VrstaObvestila vrsta, DateTime zdaj)
        {
            var uporabnik = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == r.UporabnikId)
                .Select(u => new { u.Email, u.Ime })
                .FirstOrDefaultAsync();

            // Brez e-poštnega naslova sporočila ni mogoče poslati.
            if (string.IsNullOrEmpty(uporabnik?.Email))
            {
                return;
            }

            db.EPostnaSporocila.Add(Ustvari(r, vrsta, uporabnik.Email, uporabnik.Ime, zdaj));
        }

        public static EPostnoSporocilo Ustvari(Rezervacija r, VrstaObvestila vrsta, string prejemnik, string ime, DateTime zdaj)
        {
            var prostor = r.SportniProstor!;
            var (zadeva, uvod) = vrsta switch
            {
                VrstaObvestila.Oddana => ($"Prejeli smo vašo rezervacijo #{r.Id} – {prostor.Naziv}",
                    "prejeli smo vašo rezervacijo. Upravljalec jo bo pregledal in o odločitvi vas bomo obvestili."),
                VrstaObvestila.Potrjena => ($"Potrdilo rezervacije #{r.Id} – {prostor.Naziv}",
                    "vaša rezervacija je potrjena. To sporočilo shranite kot dokazilo o rezervaciji."),
                VrstaObvestila.Zavrnjena => ($"Rezervacija #{r.Id} je zavrnjena – {prostor.Naziv}",
                    "upravljalec je žal zavrnil vašo rezervacijo." +
                    (r.RazlogZavrnitve is null ? string.Empty : $" Razlog: {r.RazlogZavrnitve}")),
                _ => ($"Rezervacija #{r.Id} je preklicana – {prostor.Naziv}",
                    "potrjujemo preklic vaše rezervacije. Termin je spet na voljo drugim uporabnikom.")
            };

            var besedilo = new StringBuilder()
                .AppendLine(string.IsNullOrWhiteSpace(ime) ? "Pozdravljeni," : $"Pozdravljeni, {ime},")
                .AppendLine()
                .AppendLine(uvod)
                .AppendLine()
                .AppendLine("Podatki o rezervaciji")
                .AppendLine($"Številka: #{r.Id}")
                .AppendLine($"Športni prostor: {prostor.Naziv}")
                .AppendLine($"Lokacija: {prostor.Naslov}, {prostor.Mesto}")
                .AppendLine($"Datum: {ImenaDni[(int)r.Zacetek.DayOfWeek]}, {r.Zacetek.ToString("d. M. yyyy", Sl)}")
                .AppendLine($"Ura: {r.Zacetek.ToString("HH:mm", Sl)}–{r.Konec.ToString("HH:mm", Sl)} " +
                    $"({SlovenskaBesedila.Ure((int)(r.Konec - r.Zacetek).TotalHours)})")
                .AppendLine($"Status: {r.Status.Opis()}")
                .AppendLine($"Cena: {Znesek(r.Cena)}")
                .AppendLine($"Plačilo: {Placilo(r)}")
                .AppendLine()
                .AppendLine("Rezervacije lahko kadarkoli pregledate v aplikaciji pod »Moje rezervacije«.")
                .AppendLine()
                .Append("Lep pozdrav,\nekipa ŠportRezerviraj")
                .ToString()
                .ReplaceLineEndings("\n");

            return new EPostnoSporocilo
            {
                UporabnikId = r.UporabnikId,
                Prejemnik = prejemnik,
                Zadeva = zadeva,
                Besedilo = besedilo,
                Poslano = zdaj,
                Rezervacija = r
            };
        }

        public static string Znesek(decimal znesek) => znesek.ToString("0.##", Sl) + " €";

        // Spletnega plačila še ni (US-29), zato znesek poravnate ob prihodu.
        private static string Placilo(Rezervacija r) =>
            r.Cena == 0
                ? "brezplačno – plačilo ni potrebno."
                : $"plačilo vnaprej ni bilo zahtevano – znesek {Znesek(r.Cena)} poravnate ob prihodu.";
    }
}
