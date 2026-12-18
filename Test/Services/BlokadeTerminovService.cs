using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidBlokade
    {
        Uspeh,
        NiNajdena,
        Prepovedano,
        Neveljavno,
        Konflikt
    }

    public record RezultatBlokade(IzidBlokade Izid, string? Sporocilo = null, BlokadaTermina? Blokada = null);

    public record BlokadeProstora(IzidBlokade Izid, SportniProstor? Prostor, IReadOnlyList<BlokadaTermina> Blokade);

    // Blokiranje terminov prostora (US-26).
    public interface IBlokadeTerminovService
    {
        // Prihajajoče blokade prostora za upravljalca.
        Task<BlokadeProstora> ZaUpravljalcaAsync(int prostorId, Izvajalec kdo);

        Task<RezultatBlokade> DodajAsync(int prostorId, BlokadaPodatki podatki, Izvajalec kdo);

        Task<RezultatBlokade> OdstraniAsync(int prostorId, int blokadaId, Izvajalec kdo);
    }

    public class BlokadeTerminovService : IBlokadeTerminovService
    {
        public const int NajdaljsaBlokadaDni = 31;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public BlokadeTerminovService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        // Blokade izbranih prostorov, ki pokrivajo vsaj del obdobja [od, do).
        internal static Task<List<BlokadaTermina>> PrekrivajoceAsync(
            ApplicationDbContext db, IReadOnlyCollection<int> prostorIdji, DateTime od, DateTime doo) =>
            db.BlokadeTerminov
                .AsNoTracking()
                .Where(b => prostorIdji.Contains(b.SportniProstorId) && b.Zacetek < doo && b.Konec > od)
                .ToListAsync();

        public async Task<BlokadeProstora> ZaUpravljalcaAsync(int prostorId, Izvajalec kdo)
        {
            var (izid, prostor) = await PreveriProstorAsync(prostorId, kdo);
            if (izid != IzidBlokade.Uspeh)
            {
                return new BlokadeProstora(izid, null, []);
            }

            var zdaj = Zdaj;
            var blokade = await _db.BlokadeTerminov
                .AsNoTracking()
                .Where(b => b.SportniProstorId == prostorId && b.Konec > zdaj)
                .OrderBy(b => b.Zacetek)
                .ToListAsync();

            return new BlokadeProstora(IzidBlokade.Uspeh, prostor, blokade);
        }

        public async Task<RezultatBlokade> DodajAsync(int prostorId, BlokadaPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var (izid, prostor) = await PreveriProstorAsync(prostorId, kdo);
            if (izid != IzidBlokade.Uspeh)
            {
                return Neuspeh(izid);
            }

            var zacetek = podatki.Zacetek!.Value;
            var konec = podatki.Konec!.Value;
            var napaka = PreveriCas(zacetek, konec, Zdaj);
            if (napaka is not null)
            {
                return new RezultatBlokade(IzidBlokade.Neveljavno, napaka);
            }

            // Aktivnih rezervacij ne prekrijemo; upravljalec jih mora najprej zavrniti.
            var rezervacij = await _db.Rezervacije.CountAsync(r =>
                r.SportniProstorId == prostorId &&
                RezervacijaService.AktivniStatusi.Contains(r.Status) &&
                r.Zacetek < konec &&
                r.Konec > zacetek);
            if (rezervacij > 0)
            {
                return new RezultatBlokade(IzidBlokade.Konflikt,
                    $"V izbranem času ima prostor aktivne rezervacije ({rezervacij}). " +
                    "Najprej jih zavrnite ali izberite drug čas.");
            }

            var obstojeca = (await PrekrivajoceAsync(_db, [prostorId], zacetek, konec)).FirstOrDefault();
            if (obstojeca is not null)
            {
                return new RezultatBlokade(IzidBlokade.Konflikt,
                    $"Izbrani čas se prekriva z obstoječo blokado ({Opis(obstojeca)}).");
            }

            var blokada = new BlokadaTermina
            {
                SportniProstorId = prostorId,
                Zacetek = zacetek,
                Konec = konec,
                Razlog = podatki.Razlog.Trim(),
                UstvarilId = kdo.Id,
                Ustvarjeno = _cas.GetUtcNow().UtcDateTime
            };

            _db.BlokadeTerminov.Add(blokada);
            await _db.SaveChangesAsync();

            return new RezultatBlokade(IzidBlokade.Uspeh,
                $"Termin {Opis(blokada)} v prostoru »{prostor!.Naziv}« je blokiran.", blokada);
        }

        public async Task<RezultatBlokade> OdstraniAsync(int prostorId, int blokadaId, Izvajalec kdo)
        {
            var (izid, prostor) = await PreveriProstorAsync(prostorId, kdo);
            if (izid != IzidBlokade.Uspeh)
            {
                return Neuspeh(izid);
            }

            var blokada = await _db.BlokadeTerminov
                .FirstOrDefaultAsync(b => b.Id == blokadaId && b.SportniProstorId == prostorId);
            if (blokada is null)
            {
                return Neuspeh(IzidBlokade.NiNajdena);
            }

            _db.BlokadeTerminov.Remove(blokada);
            await _db.SaveChangesAsync();

            return new RezultatBlokade(IzidBlokade.Uspeh,
                $"Blokada {Opis(blokada)} v prostoru »{prostor!.Naziv}« je odstranjena. Termini so spet prosti.", blokada);
        }

        // Npr. "24. 12. 2026 08:00 – 12:00".
        public static string Opis(BlokadaTermina b)
        {
            var od = b.Zacetek.ToString("d. M. yyyy HH:mm", CultureInfo.InvariantCulture);
            var doo = b.Konec.Date == b.Zacetek.Date
                ? b.Konec.ToString("HH:mm", CultureInfo.InvariantCulture)
                : b.Konec.ToString("d. M. yyyy HH:mm", CultureInfo.InvariantCulture);
            return od + " – " + doo;
        }

        private static string? PreveriCas(DateTime zacetek, DateTime konec, DateTime zdaj)
        {
            if (konec <= zacetek)
            {
                return "Konec blokade mora biti za začetkom.";
            }

            if (!JePolnaUra(zacetek) || !JePolnaUra(konec))
            {
                return "Blokada se mora začeti in končati ob polni uri.";
            }

            if (zacetek < zdaj)
            {
                return "Začetek blokade je v preteklosti. Blokirate lahko samo prihodnje termine.";
            }

            if (konec - zacetek > TimeSpan.FromDays(NajdaljsaBlokadaDni))
            {
                return $"Blokada lahko traja največ {NajdaljsaBlokadaDni} dni.";
            }

            return null;
        }

        private static bool JePolnaUra(DateTime cas) => cas.Minute == 0 && cas.Second == 0 && cas.Millisecond == 0;

        // Blokade ureja upravljalec prostora ali administrator.
        private async Task<(IzidBlokade, SportniProstor?)> PreveriProstorAsync(int prostorId, Izvajalec kdo)
        {
            var prostor = await _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId);
            if (prostor is null)
            {
                return (IzidBlokade.NiNajdena, null);
            }

            return !kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id
                ? (IzidBlokade.Prepovedano, null)
                : (IzidBlokade.Uspeh, prostor);
        }

        // Sporočilo za neobstoječ ali tuj prostor.
        public static string Sporocilo(IzidBlokade izid) =>
            izid == IzidBlokade.NiNajdena ? "Prostor ali blokada ne obstaja." : RezultatProstora.Tuj.Sporocilo!;

        private static RezultatBlokade Neuspeh(IzidBlokade izid) => new(izid, Sporocilo(izid));
    }
}
