using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    public enum IzidSlike
    {
        Uspeh,
        NiNajdena,
        Prepovedano,
        Neveljavno
    }

    public record RezultatSlike(IzidSlike Izid, string Sporocilo, int ProstorId = 0);

    /// <summary>
    /// Prostor in njegove fotografije, kot jih vidi upravljalec.
    /// </summary>
    public record SlikeZaUpravljalca(IzidSlike Izid, SportniProstor? Prostor, IReadOnlyList<int> Slike);

    /// <summary>
    /// Fotografije športnih prostorov (US-08): upravljalec jih nalaga in briše, uporabniki si jih ogledajo.
    /// </summary>
    public interface ISlikeProstorovService
    {
        /// <summary>
        /// Id-ji fotografij prostora v vrstnem redu dodajanja.
        /// </summary>
        Task<IReadOnlyList<int>> IdjiAsync(int prostorId);

        /// <summary>
        /// Naslovna (prva) fotografija za vsak prostor, ki jo ima: prostorId → slikaId.
        /// </summary>
        Task<IReadOnlyDictionary<int, int>> NaslovneAsync(IReadOnlyCollection<int> prostorIdji);

        /// <summary>
        /// Fotografija z vsebino za prikaz ali null.
        /// </summary>
        Task<SlikaProstora?> PridobiAsync(int id);

        /// <summary>
        /// Prostor in njegove fotografije, če ga izvajalec sme urejati.
        /// </summary>
        Task<SlikeZaUpravljalca> ZaUpravljalcaAsync(int prostorId, Izvajalec kdo);

        Task<RezultatSlike> DodajAsync(int prostorId, string imeDatoteke, byte[] vsebina, Izvajalec kdo);

        Task<RezultatSlike> IzbrisiAsync(int slikaId, Izvajalec kdo);
    }

    public class SlikeProstorovService : ISlikeProstorovService
    {
        public const int NajvecjaVelikost = 2 * 1024 * 1024;

        public const int NajvecSlik = 6;

        public const string NeobstojecProstor = "Prostor ne obstaja.";

        public const string TujProstor = "Ta prostor upravlja drug upravljalec.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public SlikeProstorovService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task<IReadOnlyList<int>> IdjiAsync(int prostorId)
        {
            return await _db.SlikeProstorov
                .Where(s => s.SportniProstorId == prostorId)
                .OrderBy(s => s.Id)
                .Select(s => s.Id)
                .ToListAsync();
        }

        public async Task<IReadOnlyDictionary<int, int>> NaslovneAsync(IReadOnlyCollection<int> prostorIdji)
        {
            var slike = await _db.SlikeProstorov
                .Where(s => prostorIdji.Contains(s.SportniProstorId))
                .GroupBy(s => s.SportniProstorId)
                .Select(g => new { ProstorId = g.Key, SlikaId = g.Min(s => s.Id) })
                .ToListAsync();

            return slike.ToDictionary(s => s.ProstorId, s => s.SlikaId);
        }

        public async Task<SlikaProstora?> PridobiAsync(int id)
        {
            return await _db.SlikeProstorov.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<SlikeZaUpravljalca> ZaUpravljalcaAsync(int prostorId, Izvajalec kdo)
        {
            var prostor = await _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId);
            if (prostor is null)
            {
                return new SlikeZaUpravljalca(IzidSlike.NiNajdena, null, []);
            }

            if (!SmeUrejati(prostor, kdo))
            {
                return new SlikeZaUpravljalca(IzidSlike.Prepovedano, null, []);
            }

            return new SlikeZaUpravljalca(IzidSlike.Uspeh, prostor, await IdjiAsync(prostorId));
        }

        public async Task<RezultatSlike> DodajAsync(int prostorId, string imeDatoteke, byte[] vsebina, Izvajalec kdo)
        {
            var prostor = await _db.SportniProstori.FirstOrDefaultAsync(p => p.Id == prostorId);
            if (prostor is null)
            {
                return new RezultatSlike(IzidSlike.NiNajdena, NeobstojecProstor, prostorId);
            }

            if (!SmeUrejati(prostor, kdo))
            {
                return new RezultatSlike(IzidSlike.Prepovedano, TujProstor, prostorId);
            }

            var napaka = PreveriDatoteko(vsebina, out var vrsta);
            if (napaka is null && await _db.SlikeProstorov.CountAsync(s => s.SportniProstorId == prostorId) >= NajvecSlik)
            {
                napaka = $"Prostor ima lahko največ {NajvecSlik} fotografij. Najprej izbrišite katero od obstoječih.";
            }

            if (napaka is not null)
            {
                return new RezultatSlike(IzidSlike.Neveljavno, napaka, prostorId);
            }

            _db.SlikeProstorov.Add(new SlikaProstora
            {
                SportniProstorId = prostorId,
                Ime = Ime(imeDatoteke),
                VrstaVsebine = vrsta!,
                Vsebina = vsebina,
                Dodano = _cas.GetUtcNow().UtcDateTime
            });
            await _db.SaveChangesAsync();

            return new RezultatSlike(IzidSlike.Uspeh, "Fotografija je dodana.", prostorId);
        }

        public async Task<RezultatSlike> IzbrisiAsync(int slikaId, Izvajalec kdo)
        {
            var slika = await _db.SlikeProstorov
                .Include(s => s.SportniProstor)
                .FirstOrDefaultAsync(s => s.Id == slikaId);
            if (slika is null)
            {
                return new RezultatSlike(IzidSlike.NiNajdena, "Fotografija ne obstaja.");
            }

            if (!SmeUrejati(slika.SportniProstor!, kdo))
            {
                return new RezultatSlike(IzidSlike.Prepovedano, TujProstor, slika.SportniProstorId);
            }

            _db.SlikeProstorov.Remove(slika);
            await _db.SaveChangesAsync();
            return new RezultatSlike(IzidSlike.Uspeh, "Fotografija je izbrisana.", slika.SportniProstorId);
        }

        /// <summary>
        /// Vrsto slike ugotovi iz prvih bajtov datoteke (JPEG, PNG, GIF, WebP) ali vrne null.
        /// Končnici in podatku brskalnika ne zaupamo, ker ju je mogoče ponarediti.
        /// </summary>
        public static string? ZaznajVrsto(byte[] vsebina)
        {
            static bool Zacne(byte[] b, int odmik, params byte[] vzorec) =>
                b.Length >= odmik + vzorec.Length && b.AsSpan(odmik, vzorec.Length).SequenceEqual(vzorec);

            if (Zacne(vsebina, 0, 0xFF, 0xD8, 0xFF))
            {
                return "image/jpeg";
            }

            if (Zacne(vsebina, 0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A))
            {
                return "image/png";
            }

            if (Zacne(vsebina, 0, (byte)'G', (byte)'I', (byte)'F', (byte)'8'))
            {
                return "image/gif";
            }

            if (Zacne(vsebina, 0, (byte)'R', (byte)'I', (byte)'F', (byte)'F') &&
                Zacne(vsebina, 8, (byte)'W', (byte)'E', (byte)'B', (byte)'P'))
            {
                return "image/webp";
            }

            return null;
        }

        private static string? PreveriDatoteko(byte[] vsebina, out string? vrsta)
        {
            vrsta = null;
            if (vsebina.Length == 0)
            {
                return "Izberite fotografijo, ki jo želite dodati.";
            }

            if (vsebina.Length > NajvecjaVelikost)
            {
                return "Fotografija je prevelika. Največja dovoljena velikost je 2 MB.";
            }

            vrsta = ZaznajVrsto(vsebina);
            return vrsta is null ? "Dovoljene so samo fotografije v obliki JPG, PNG, GIF ali WebP." : null;
        }

        private static string Ime(string imeDatoteke)
        {
            // Brskalniki včasih pošljejo celo pot (npr. C:\Slike\dvorana.jpg) – obdržimo samo ime.
            var ime = imeDatoteke.Split('\\', '/').Last().Trim();
            if (ime.Length == 0)
            {
                ime = "fotografija";
            }

            return ime.Length > 200 ? ime[..200] : ime;
        }

        private static bool SmeUrejati(SportniProstor prostor, Izvajalec kdo) =>
            kdo.JeAdministrator || prostor.UpravljalecId == kdo.Id;
    }
}
