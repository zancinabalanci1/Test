using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    /// <summary>
    /// Obvestila in opomniki o rezervacijah (US-16).
    /// </summary>
    public interface IObvestilaService
    {
        /// <summary>
        /// Najnovejša obvestila uporabnika (najprej neprebrana). Pred tem ustvari morebitne nove opomnike.
        /// </summary>
        Task<IReadOnlyList<Obvestilo>> PridobiAsync(string uporabnikId);

        /// <summary>
        /// Število neprebranih obvestil (za zvonček v meniju). Pred tem ustvari morebitne nove opomnike.
        /// </summary>
        Task<int> SteviloNeprebranihAsync(string uporabnikId);

        /// <summary>
        /// Označi obvestilo kot prebrano. Vrne false, če obvestilo ne obstaja ali ni od uporabnika.
        /// </summary>
        Task<bool> OznaciPrebranoAsync(int id, string uporabnikId);

        /// <summary>
        /// Označi vsa obvestila uporabnika kot prebrana in vrne, koliko jih je bilo neprebranih.
        /// </summary>
        Task<int> OznaciVsaPrebranaAsync(string uporabnikId);

        /// <summary>
        /// Izbriše obvestilo. Vrne false, če obvestilo ne obstaja ali ni od uporabnika.
        /// </summary>
        Task<bool> IzbrisiAsync(int id, string uporabnikId);

        /// <summary>
        /// Ustvari opomnike za potrjene rezervacije, ki se začnejo danes ali jutri, in vrne njihovo število.
        /// Za vsako rezervacijo nastane največ en opomnik.
        /// </summary>
        Task<int> UstvariOpomnikeAsync(string uporabnikId);
    }

    public class ObvestilaService : IObvestilaService
    {
        /// <summary>
        /// Koliko obvestil največ prikažemo – starejša ostanejo v bazi, a niso več pomembna.
        /// </summary>
        public const int NajvecObvestil = 50;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public ObvestilaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<Obvestilo>> PridobiAsync(string uporabnikId)
        {
            await UstvariOpomnikeAsync(uporabnikId);

            return await _db.Obvestila
                .AsNoTracking()
                .Where(o => o.UporabnikId == uporabnikId)
                .OrderBy(o => o.Prebrano)
                .ThenByDescending(o => o.Ustvarjeno)
                .ThenByDescending(o => o.Id)
                .Take(NajvecObvestil)
                .ToListAsync();
        }

        public async Task<int> SteviloNeprebranihAsync(string uporabnikId)
        {
            await UstvariOpomnikeAsync(uporabnikId);
            return await _db.Obvestila.CountAsync(o => o.UporabnikId == uporabnikId && !o.Prebrano);
        }

        public async Task<bool> OznaciPrebranoAsync(int id, string uporabnikId)
        {
            var obvestilo = await NajdiAsync(id, uporabnikId);
            if (obvestilo is null)
            {
                return false;
            }

            obvestilo.Prebrano = true;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<int> OznaciVsaPrebranaAsync(string uporabnikId)
        {
            return await _db.Obvestila
                .Where(o => o.UporabnikId == uporabnikId && !o.Prebrano)
                .ExecuteUpdateAsync(n => n.SetProperty(o => o.Prebrano, true));
        }

        public async Task<bool> IzbrisiAsync(int id, string uporabnikId)
        {
            var obvestilo = await NajdiAsync(id, uporabnikId);
            if (obvestilo is null)
            {
                return false;
            }

            _db.Obvestila.Remove(obvestilo);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<int> UstvariOpomnikeAsync(string uporabnikId)
        {
            var zdaj = Zdaj;
            var konecJutri = DateOnly.FromDateTime(zdaj).AddDays(2).ToDateTime(TimeOnly.MinValue);

            var brezOpomnika = await _db.Rezervacije
                .Include(r => r.SportniProstor)
                .Where(r => r.UporabnikId == uporabnikId
                    && r.Status == StatusRezervacije.Potrjena
                    && r.Zacetek > zdaj
                    && r.Zacetek < konecJutri)
                .Where(r => !_db.Obvestila.Any(o => o.RezervacijaId == r.Id && o.Vrsta == VrstaObvestila.Opomnik))
                .ToListAsync();

            foreach (var rezervacija in brezOpomnika)
            {
                _db.Obvestila.Add(ObvestilaBesedila.Ustvari(rezervacija, VrstaObvestila.Opomnik, zdaj));
            }

            if (brezOpomnika.Count > 0)
            {
                await _db.SaveChangesAsync();
            }

            return brezOpomnika.Count;
        }

        // Tuja obvestila obravnavamo enako kot neobstoječa – uporabnik ne izve, da obstajajo.
        private Task<Obvestilo?> NajdiAsync(int id, string uporabnikId) =>
            _db.Obvestila.FirstOrDefaultAsync(o => o.Id == id && o.UporabnikId == uporabnikId);
    }

    /// <summary>
    /// Besedila obvestil. Uporabljajo jih vsi servisi, ki spreminjajo rezervacije,
    /// da obvestilo nastane v isti transakciji kot sprememba (US-16).
    /// </summary>
    public static class ObvestilaBesedila
    {
        private static readonly CultureInfo Sl = CultureInfo.InvariantCulture;

        /// <summary>
        /// Opis termina, npr. "18. 12. 2026, 10:00–11:00". Rezervacija mora imeti naložen prostor.
        /// </summary>
        public static string Termin(Rezervacija r) =>
            $"{r.Zacetek.ToString("d. M. yyyy", Sl)}, {r.Zacetek.ToString("HH:mm", Sl)}–{r.Konec.ToString("HH:mm", Sl)}";

        /// <summary>
        /// Ustvari (še neshranjeno) obvestilo za lastnika rezervacije.
        /// </summary>
        public static Obvestilo Ustvari(Rezervacija r, VrstaObvestila vrsta, DateTime zdaj)
        {
            var opis = $"#{r.Id} – {r.SportniProstor!.Naziv}, {Termin(r)}";
            var (naslov, besedilo) = vrsta switch
            {
                VrstaObvestila.Oddana => ("Rezervacija oddana",
                    $"Vaša rezervacija {opis} čaka na potrditev upravljalca."),
                VrstaObvestila.Potrjena => ("Rezervacija potrjena",
                    $"Upravljalec je potrdil vašo rezervacijo {opis}."),
                VrstaObvestila.Zavrnjena => ("Rezervacija zavrnjena",
                    $"Upravljalec je zavrnil vašo rezervacijo {opis}." +
                    (r.RazlogZavrnitve is null ? string.Empty : $" Razlog: {r.RazlogZavrnitve}")),
                VrstaObvestila.Preklicana => ("Rezervacija preklicana",
                    $"Preklicali ste rezervacijo {opis}. Termin je spet prost."),
                _ => ("Opomnik na termin",
                    $"{Dan(r.Zacetek, zdaj)} ob {r.Zacetek.ToString("HH:mm", Sl)} imate rezervacijo {opis}.")
            };

            return new Obvestilo
            {
                UporabnikId = r.UporabnikId,
                Rezervacija = r,
                Vrsta = vrsta,
                Naslov = naslov,
                Besedilo = besedilo,
                Ustvarjeno = zdaj
            };
        }

        private static string Dan(DateTime termin, DateTime zdaj) =>
            termin.Date == zdaj.Date ? "Danes" : "Jutri";
    }
}
