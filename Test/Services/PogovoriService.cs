using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidPogovora
    {
        Uspeh,
        NiNajden,
        Prepovedano,
        Neveljavno
    }

    public record RezultatPogovora(
        IzidPogovora Izid, string? Sporocilo = null, PogovorPodrobno? Pogovor = null, SporociloPogovoraDto? Novo = null, bool Nov = false);

    // Neposredno sporočanje med uporabnikom in upravljalcem prostora (US-35).
    public interface IPogovoriService
    {
        // Pogovori, v katerih sodeluje uporabnik, najnovejši najprej.
        Task<IReadOnlyList<PogovorVrstica>> MojiAsync(string uporabnikId);

        Task<int> NeprebranihAsync(string uporabnikId);

        // Vrne pogovor z zgodovino in prejeta sporočila označi kot prebrana.
        Task<RezultatPogovora> OdpriAsync(int id, string uporabnikId);

        // Začne pogovor o prostoru (ali nadaljuje obstoječega) s prvim sporočilom.
        Task<RezultatPogovora> ZacniAsync(string uporabnikId, ZacetekPogovora podatki);

        Task<RezultatPogovora> PosljiAsync(int id, string uporabnikId, SporociloPodatki podatki);
    }

    public class PogovoriService : IPogovoriService
    {
        public const string NeobstojecPogovor = "Pogovor ne obstaja.";
        public const string TujPogovor = "Do tega pogovora nimate dostopa.";
        public const string SvojProstor = "Ta prostor upravljate sami, zato pogovora z upravljalcem ne morete začeti.";
        public const string BrezUpravljalca = "Prostor nima upravljalca, s katerim bi se lahko pogovarjali.";
        public const string NeznanUporabnik = "Neznan uporabnik";
        public const int DolzinaPredogleda = 80;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public PogovoriService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<PogovorVrstica>> MojiAsync(string uporabnikId)
        {
            var pogovori = await _db.Pogovori.AsNoTracking()
                .Include(p => p.SportniProstor)
                .Include(p => p.Sporocila)
                .Where(p => p.UporabnikId == uporabnikId || p.UpravljalecId == uporabnikId)
                .ToListAsync();
            var imena = await ImenaAsync(pogovori.Select(p => Sogovornik(p, uporabnikId)));

            return pogovori
                .OrderByDescending(p => p.ZadnjaAktivnost).ThenByDescending(p => p.Id)
                .Select(p => new PogovorVrstica(
                    p.Id,
                    p.SportniProstorId,
                    p.SportniProstor!.Naziv,
                    Ime(imena, Sogovornik(p, uporabnikId)),
                    p.UpravljalecId == uporabnikId,
                    Predogled(p.Sporocila.OrderBy(s => s.Poslano).ThenBy(s => s.Id).Last().Besedilo),
                    p.ZadnjaAktivnost,
                    p.Sporocila.Count(s => s.PosiljateljId != uporabnikId && s.Prebrano == null)))
                .ToList();
        }

        public Task<int> NeprebranihAsync(string uporabnikId) =>
            _db.SporocilaPogovorov.CountAsync(s => s.PosiljateljId != uporabnikId && s.Prebrano == null &&
                (s.Pogovor!.UporabnikId == uporabnikId || s.Pogovor.UpravljalecId == uporabnikId));

        public async Task<RezultatPogovora> OdpriAsync(int id, string uporabnikId)
        {
            var pogovor = await _db.Pogovori.Include(p => p.SportniProstor).Include(p => p.Sporocila).FirstOrDefaultAsync(p => p.Id == id);
            if (pogovor is null)
            {
                return new RezultatPogovora(IzidPogovora.NiNajden, NeobstojecPogovor);
            }

            // Dostop do pogovora imata samo njegova udeleženca.
            if (!pogovor.JeUdelezenec(uporabnikId))
            {
                return new RezultatPogovora(IzidPogovora.Prepovedano, TujPogovor);
            }

            OznaciPrebrana(pogovor, uporabnikId);
            await _db.SaveChangesAsync();
            return new RezultatPogovora(IzidPogovora.Uspeh, Pogovor: await PodrobnoAsync(pogovor, pogovor.SportniProstor!.Naziv, uporabnikId));
        }

        public async Task<RezultatPogovora> ZacniAsync(string uporabnikId, ZacetekPogovora podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var prostor = await _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == podatki.ProstorId);
            if (prostor is null)
            {
                return new RezultatPogovora(IzidPogovora.NiNajden, RezultatProstora.Neobstojec.Sporocilo);
            }

            if (prostor.UpravljalecId is null)
            {
                return new RezultatPogovora(IzidPogovora.Neveljavno, BrezUpravljalca);
            }

            if (prostor.UpravljalecId == uporabnikId)
            {
                return new RezultatPogovora(IzidPogovora.Neveljavno, SvojProstor);
            }

            // O istem prostoru uporabnik nadaljuje obstoječi pogovor.
            var pogovor = await _db.Pogovori.Include(p => p.Sporocila)
                .FirstOrDefaultAsync(p => p.SportniProstorId == prostor.Id && p.UporabnikId == uporabnikId);
            var nov = false;
            if (pogovor is null)
            {
                nov = true;
                pogovor = new Pogovor { SportniProstorId = prostor.Id, UporabnikId = uporabnikId, UpravljalecId = prostor.UpravljalecId, Zacet = Zdaj };
                _db.Pogovori.Add(pogovor);
            }

            var sporocilo = Dodaj(pogovor, uporabnikId, podatki.Besedilo!);
            OznaciPrebrana(pogovor, uporabnikId);
            await _db.SaveChangesAsync();

            var podrobno = await PodrobnoAsync(pogovor, prostor.Naziv, uporabnikId);
            return new RezultatPogovora(IzidPogovora.Uspeh, Pogovor: podrobno, Novo: podrobno.Sporocila.Single(s => s.Id == sporocilo.Id), Nov: nov);
        }

        public async Task<RezultatPogovora> PosljiAsync(int id, string uporabnikId, SporociloPodatki podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var pogovor = await _db.Pogovori.Include(p => p.Sporocila).FirstOrDefaultAsync(p => p.Id == id);
            if (pogovor is null)
            {
                return new RezultatPogovora(IzidPogovora.NiNajden, NeobstojecPogovor);
            }

            if (!pogovor.JeUdelezenec(uporabnikId))
            {
                return new RezultatPogovora(IzidPogovora.Prepovedano, TujPogovor);
            }

            // Kdor odgovori, je prejeta sporočila prebral.
            var sporocilo = Dodaj(pogovor, uporabnikId, podatki.Besedilo!);
            OznaciPrebrana(pogovor, uporabnikId);
            await _db.SaveChangesAsync();

            var imena = await ImenaAsync([uporabnikId]);
            return new RezultatPogovora(IzidPogovora.Uspeh, Novo: Dto(sporocilo, imena, uporabnikId));
        }

        public static string Predogled(string besedilo) =>
            besedilo.Length <= DolzinaPredogleda ? besedilo : besedilo[..(DolzinaPredogleda - 1)].TrimEnd() + "…";

        private SporociloPogovora Dodaj(Pogovor pogovor, string posiljateljId, string besedilo)
        {
            var sporocilo = new SporociloPogovora { PosiljateljId = posiljateljId, Besedilo = besedilo.Trim(), Poslano = Zdaj };
            pogovor.Sporocila.Add(sporocilo);
            pogovor.ZadnjaAktivnost = sporocilo.Poslano;
            return sporocilo;
        }

        private void OznaciPrebrana(Pogovor pogovor, string uporabnikId)
        {
            var zdaj = Zdaj;
            foreach (var sporocilo in pogovor.Sporocila.Where(s => s.PosiljateljId != uporabnikId && s.Prebrano == null))
            {
                sporocilo.Prebrano = zdaj;
            }
        }

        private async Task<PogovorPodrobno> PodrobnoAsync(Pogovor pogovor, string prostor, string uporabnikId)
        {
            var imena = await ImenaAsync([pogovor.UporabnikId, pogovor.UpravljalecId]);
            return new PogovorPodrobno(
                pogovor.Id,
                pogovor.SportniProstorId,
                prostor,
                Ime(imena, Sogovornik(pogovor, uporabnikId)),
                pogovor.UpravljalecId == uporabnikId,
                pogovor.Sporocila.OrderBy(s => s.Poslano).ThenBy(s => s.Id).Select(s => Dto(s, imena, uporabnikId)).ToList());
        }

        private static SporociloPogovoraDto Dto(SporociloPogovora s, IReadOnlyDictionary<string, string> imena, string uporabnikId) =>
            new(s.Id, Ime(imena, s.PosiljateljId), s.PosiljateljId == uporabnikId, s.Besedilo, s.Poslano, s.Prebrano != null);

        private static string Sogovornik(Pogovor pogovor, string uporabnikId) =>
            pogovor.UporabnikId == uporabnikId ? pogovor.UpravljalecId : pogovor.UporabnikId;

        private static string Ime(IReadOnlyDictionary<string, string> imena, string id) =>
            imena.TryGetValue(id, out var ime) ? ime : NeznanUporabnik;

        private async Task<IReadOnlyDictionary<string, string>> ImenaAsync(IEnumerable<string> idji)
        {
            var seznam = idji.Distinct().ToList();
            return await _db.Users.AsNoTracking().Where(u => seznam.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.PolnoIme);
        }
    }
}
