using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    public enum IzidPriljubljenega
    {
        Uspeh,
        NiNajden,
        ZeObstaja
    }

    public record RezultatPriljubljenega(IzidPriljubljenega Izid, string Sporocilo, SportniProstor? Prostor = null);

    // Priljubljeni prostori uporabnika; shranjeni so v bazi, zato ostanejo tudi po ponovni prijavi (US-09).
    public interface IPriljubljeniService
    {
        // Aktivni priljubljeni prostori, nazadnje dodani najprej.
        Task<IReadOnlyList<SportniProstor>> SeznamAsync(string uporabnikId);

        // Id-ji priljubljenih prostorov (za srčke na seznamu).
        Task<IReadOnlySet<int>> IdjiAsync(string uporabnikId);

        Task<RezultatPriljubljenega> DodajAsync(string uporabnikId, int prostorId);

        Task<RezultatPriljubljenega> OdstraniAsync(string uporabnikId, int prostorId);
    }

    public class PriljubljeniService : IPriljubljeniService
    {
        public const string NeobstojecProstor = "Izbrani športni prostor ne obstaja.";
        public const string NiMedPriljubljenimi = "Prostora ni med priljubljenimi.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public PriljubljeniService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task<IReadOnlyList<SportniProstor>> SeznamAsync(string uporabnikId)
        {
            return await _db.PriljubljeniProstori
                .AsNoTracking()
                .Where(p => p.UporabnikId == uporabnikId && p.SportniProstor!.Aktiven)
                .OrderByDescending(p => p.Dodano)
                .Select(p => p.SportniProstor!)
                .ToListAsync();
        }

        public async Task<IReadOnlySet<int>> IdjiAsync(string uporabnikId)
        {
            var idji = await _db.PriljubljeniProstori
                .Where(p => p.UporabnikId == uporabnikId)
                .Select(p => p.SportniProstorId)
                .ToListAsync();
            return idji.ToHashSet();
        }

        public async Task<RezultatPriljubljenega> DodajAsync(string uporabnikId, int prostorId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var prostor = await _db.SportniProstori
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);
            if (prostor is null)
            {
                return new RezultatPriljubljenega(IzidPriljubljenega.NiNajden, NeobstojecProstor);
            }

            if (await _db.PriljubljeniProstori.AnyAsync(p => p.UporabnikId == uporabnikId && p.SportniProstorId == prostorId))
            {
                return new RezultatPriljubljenega(IzidPriljubljenega.ZeObstaja,
                    $"Prostor »{prostor.Naziv}« je že med priljubljenimi.", prostor);
            }

            _db.PriljubljeniProstori.Add(new PriljubljenProstor
            {
                UporabnikId = uporabnikId,
                SportniProstorId = prostorId,
                Dodano = _cas.GetUtcNow().UtcDateTime
            });
            await _db.SaveChangesAsync();

            return new RezultatPriljubljenega(IzidPriljubljenega.Uspeh,
                $"Prostor »{prostor.Naziv}« je dodan med priljubljene.", prostor);
        }

        public async Task<RezultatPriljubljenega> OdstraniAsync(string uporabnikId, int prostorId)
        {
            var priljubljen = await _db.PriljubljeniProstori
                .Include(p => p.SportniProstor)
                .FirstOrDefaultAsync(p => p.UporabnikId == uporabnikId && p.SportniProstorId == prostorId);
            if (priljubljen is null)
            {
                return new RezultatPriljubljenega(IzidPriljubljenega.NiNajden, NiMedPriljubljenimi);
            }

            _db.PriljubljeniProstori.Remove(priljubljen);
            await _db.SaveChangesAsync();

            return new RezultatPriljubljenega(IzidPriljubljenega.Uspeh,
                $"Prostor »{priljubljen.SportniProstor!.Naziv}« je odstranjen iz priljubljenih.", priljubljen.SportniProstor);
        }
    }
}
