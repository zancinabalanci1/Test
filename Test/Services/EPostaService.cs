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
            var uporabnik = await PrejemnikAsync(db, r);
            if (uporabnik is null)
            {
                return;
            }

            // Podatek o plačilu (US-29), če je rezervacija že plačana.
            var placilo = await db.Placila
                .AsNoTracking()
                .Where(p => p.RezervacijaId == r.Id && p.Status != StatusPlacila.Zavrnjeno)
                .OrderByDescending(p => p.Id)
                .FirstOrDefaultAsync();

            db.EPostnaSporocila.Add(Ustvari(r, vrsta, uporabnik.Value.Email, uporabnik.Value.Ime, zdaj, placilo));
        }

        // Potrdilo o uspešnem plačilu (US-29).
        public static async Task DodajPotrdiloPlacilaAsync(ApplicationDbContext db, Rezervacija r, Placilo placilo, DateTime zdaj)
        {
            var uporabnik = await PrejemnikAsync(db, r);
            if (uporabnik is not null)
            {
                db.EPostnaSporocila.Add(UstvariPotrdiloPlacila(r, placilo, uporabnik.Value.Email, uporabnik.Value.Ime, zdaj));
            }
        }

        // Obvestilo o vračilu denarja (US-31).
        public static async Task DodajObvestiloVracilaAsync(ApplicationDbContext db, Rezervacija r, Placilo placilo, Vracilo vracilo, DateTime zdaj)
        {
            var uporabnik = await PrejemnikAsync(db, r);
            if (uporabnik is not null)
            {
                db.EPostnaSporocila.Add(Sestavi(r, $"Vračilo denarja za rezervacijo #{r.Id} – {r.SportniProstor!.Naziv}",
                    $"na vašo kartico smo vrnili {Znesek(vracilo.Znesek)} od plačanih {Znesek(placilo.Znesek)} ({vracilo.Pravilo}) " +
                    "Denar bo na računu v nekaj delovnih dneh.",
                    uporabnik.Value.Email, uporabnik.Value.Ime, zdaj, placilo));
            }
        }

        public static EPostnoSporocilo Ustvari(
            Rezervacija r, VrstaObvestila vrsta, string prejemnik, string ime, DateTime zdaj, Placilo? placilo = null)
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

            // Ob oddaji in potrditvi uporabnik prejme še pravila in informacije o prostoru (US-36).
            var informacije = vrsta is VrstaObvestila.Oddana or VrstaObvestila.Potrjena ? InformacijeOProstoru(r) : null;
            return Sestavi(r, zadeva, uvod, prejemnik, ime, zdaj, placilo, informacije);
        }

        // Delovni čas na dan rezervacije, kapaciteta, pomembne informacije in pravila uporabe (US-36).
        public static string InformacijeOProstoru(Rezervacija r)
        {
            var prostor = r.SportniProstor!;
            var (_, od, doo) = Urnik.DelovniCas(prostor, r.Zacetek.DayOfWeek);
            var besedilo = new StringBuilder()
                .AppendLine("Pomembne informacije o prostoru")
                .AppendLine($"Delovni čas na dan rezervacije: {Urnik.Cas(od, doo)}")
                .AppendLine($"Kapaciteta: do {prostor.Kapaciteta} oseb");
            foreach (var vrstica in PravilaService.Vrstice(prostor.PomembneInformacije))
            {
                besedilo.AppendLine(vrstica);
            }

            var pravila = PravilaService.Vrstice(prostor.PravilaUporabe);
            if (pravila.Count > 0)
            {
                besedilo.AppendLine().AppendLine("Pravila uporabe prostora");
                foreach (var pravilo in pravila)
                {
                    besedilo.AppendLine("– " + pravilo);
                }
            }

            return besedilo.AppendLine().ToString().ReplaceLineEndings("\n");
        }

        public static EPostnoSporocilo UstvariPotrdiloPlacila(Rezervacija r, Placilo placilo, string prejemnik, string ime, DateTime zdaj) =>
            Sestavi(r, $"Potrdilo o plačilu rezervacije #{r.Id} – {r.SportniProstor!.Naziv}",
                $"prejeli smo vaše plačilo v znesku {Znesek(placilo.Znesek)}. Rezervacija je s tem plačana.",
                prejemnik, ime, zdaj, placilo);

        private static EPostnoSporocilo Sestavi(
            Rezervacija r, string zadeva, string uvod, string prejemnik, string ime, DateTime zdaj, Placilo? placilo,
            string? informacije = null)
        {
            var prostor = r.SportniProstor!;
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
                .AppendLine($"Plačilo: {Placilo(r, placilo)}")
                .AppendLine()
                .Append(informacije)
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

        // Brez e-poštnega naslova sporočila ni mogoče poslati.
        private static async Task<(string Email, string Ime)?> PrejemnikAsync(ApplicationDbContext db, Rezervacija r)
        {
            var uporabnik = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == r.UporabnikId)
                .Select(u => new { u.Email, u.Ime })
                .FirstOrDefaultAsync();

            return string.IsNullOrEmpty(uporabnik?.Email) ? null : (uporabnik.Email, uporabnik.Ime);
        }

        private static string Placilo(Rezervacija r, Placilo? placilo) => placilo switch
        {
            { Status: StatusPlacila.Uspesno } =>
                $"plačano s kartico {placilo.Kartica} dne {placilo.Ustvarjeno.ToString("d. M. yyyy", Sl)} (referenca {placilo.Referenca}).",
            { Status: StatusPlacila.Vrnjeno } =>
                $"plačilo {Znesek(placilo.Znesek)} je bilo vrnjeno na kartico {placilo.Kartica} (referenca {placilo.Referenca}).",
            _ when r.Cena == 0 => "brezplačno – plačilo ni potrebno.",
            _ => $"še ni plačano – znesek {Znesek(r.Cena)} lahko plačate spletno (Moje rezervacije) ali ob prihodu."
        };
    }
}
