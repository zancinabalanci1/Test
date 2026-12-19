using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidOcene
    {
        Oddana,
        Posodobljena,
        NiNajden,
        NiUpravicen
    }

    public record RezultatOcene(IzidOcene Izid, string Sporocilo, Ocena? Ocena = null);

    // Ocenjevanje prostorov po uporabi (US-34).
    public interface IOceneService
    {
        // Povprečne ocene več prostorov (za seznam).
        Task<IReadOnlyDictionary<int, PovzetekOcen>> PovzetkiAsync(IReadOnlyCollection<int> prostorIdji);

        // Ocene aktivnega prostora ali null; uporabnikId je null za neprijavljene.
        Task<OceneProstora?> ZaProstorAsync(int prostorId, string? uporabnikId);

        Task<RezultatOcene> OddajAsync(int prostorId, string uporabnikId, OcenaPodatki podatki);

        // Izbriše svojo oceno; false, če je ni.
        Task<bool> IzbrisiAsync(int prostorId, string uporabnikId);
    }

    public class OceneService : IOceneService
    {
        public const string NeobstojecProstor = "Izbrani športni prostor ne obstaja.";
        public const string NiUporabe = "Prostor lahko ocenite šele po uporabi – po potrjeni rezervaciji, ki se je že končala.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public OceneService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyDictionary<int, PovzetekOcen>> PovzetkiAsync(IReadOnlyCollection<int> prostorIdji)
        {
            var povzetki = await _db.Ocene
                .Where(o => prostorIdji.Contains(o.SportniProstorId))
                .GroupBy(o => o.SportniProstorId)
                .Select(g => new { Id = g.Key, Povprecje = g.Average(o => o.Vrednost), Stevilo = g.Count() })
                .ToListAsync();
            return povzetki.ToDictionary(p => p.Id, p => new PovzetekOcen(Math.Round(p.Povprecje, 1), p.Stevilo));
        }

        public async Task<OceneProstora?> ZaProstorAsync(int prostorId, string? uporabnikId)
        {
            if (!await _db.SportniProstori.AnyAsync(p => p.Id == prostorId && p.Aktiven))
            {
                return null;
            }

            var ocene = await (
                from o in _db.Ocene
                where o.SportniProstorId == prostorId
                join u in _db.Users on o.UporabnikId equals u.Id into avtorji
                from u in avtorji.DefaultIfEmpty()
                orderby o.Oddano descending, o.Id descending
                select new { o, u.Ime, u.Priimek })
                .AsNoTracking()
                .ToListAsync();

            var prikaz = ocene
                .Select(x => new OcenaPrikaz(x.o.Id, Avtor(x.Ime, x.Priimek), x.o.Vrednost, x.o.Mnenje, x.o.Oddano, x.o.UporabnikId == uporabnikId))
                .ToList();
            var povzetek = prikaz.Count == 0
                ? PovzetekOcen.Prazen
                : new PovzetekOcen(Math.Round(prikaz.Average(o => o.Vrednost), 1), prikaz.Count);
            var lahkoOceni = uporabnikId is not null && await JeUporabilAsync(prostorId, uporabnikId);

            return new OceneProstora(prostorId, povzetek, prikaz, lahkoOceni, prikaz.FirstOrDefault(o => o.JeMoja));
        }

        public async Task<RezultatOcene> OddajAsync(int prostorId, string uporabnikId, OcenaPodatki podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var prostor = await _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return new RezultatOcene(IzidOcene.NiNajden, NeobstojecProstor);
            }

            if (!await JeUporabilAsync(prostorId, uporabnikId))
            {
                return new RezultatOcene(IzidOcene.NiUpravicen, NiUporabe);
            }

            var ocena = await _db.Ocene.FirstOrDefaultAsync(o => o.SportniProstorId == prostorId && o.UporabnikId == uporabnikId);
            var nova = ocena is null;
            if (nova)
            {
                ocena = new Ocena { SportniProstorId = prostorId, UporabnikId = uporabnikId };
                _db.Ocene.Add(ocena);
            }

            ocena!.Vrednost = podatki.Vrednost;
            ocena.Mnenje = string.IsNullOrWhiteSpace(podatki.Mnenje) ? null : podatki.Mnenje.Trim();
            ocena.Oddano = Zdaj;
            await _db.SaveChangesAsync();

            return nova
                ? new RezultatOcene(IzidOcene.Oddana, $"Hvala! Vaša ocena ({ocena.Vrednost}/5) za »{prostor.Naziv}« je shranjena.", ocena)
                : new RezultatOcene(IzidOcene.Posodobljena, $"Vaša ocena za »{prostor.Naziv}« je posodobljena ({ocena.Vrednost}/5).", ocena);
        }

        public async Task<bool> IzbrisiAsync(int prostorId, string uporabnikId)
        {
            var ocena = await _db.Ocene.FirstOrDefaultAsync(o => o.SportniProstorId == prostorId && o.UporabnikId == uporabnikId);
            if (ocena is null)
            {
                return false;
            }

            _db.Ocene.Remove(ocena);
            await _db.SaveChangesAsync();
            return true;
        }

        // Npr. "Ana N." (zasebnost: priimek samo z začetnico).
        public static string Avtor(string? ime, string? priimek) =>
            string.IsNullOrWhiteSpace(ime) ? "Uporabnik"
            : string.IsNullOrWhiteSpace(priimek) ? ime
            : $"{ime} {priimek[0]}.";

        // Uporabnik je prostor uporabil, če ima potrjeno rezervacijo, ki se je že končala.
        private Task<bool> JeUporabilAsync(int prostorId, string uporabnikId)
        {
            var zdaj = Zdaj;
            return _db.Rezervacije.AnyAsync(r =>
                r.SportniProstorId == prostorId &&
                r.UporabnikId == uporabnikId &&
                r.Status == StatusRezervacije.Potrjena &&
                r.Konec <= zdaj);
        }
    }
}
