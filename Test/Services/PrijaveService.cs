using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidPrijave
    {
        Uspeh,
        NiNajdena,
        Neveljavno,
        Podvojena,
        ZeObravnavana
    }

    public record RezultatPrijave(IzidPrijave Izid, string Sporocilo, PrijavaVsebine? Prijava = null);

    // Prijave neustreznih mnenj in uporabnikov ter njihova obravnava (US-38).
    public interface IPrijaveService
    {
        Task<RezultatPrijave> OddajAsync(string prijaviteljId, PrijavaPodatki podatki);

        // Prijave, ki jih je oddal uporabnik, najnovejše najprej.
        Task<IReadOnlyList<PrijavaVsebine>> MojeAsync(string prijaviteljId);

        // Za administratorja: odprte najprej, nato najnovejše.
        Task<IReadOnlyList<PrijavaVrstica>> SeznamAsync(StatusPrijave? status);

        Task<PrijavaVsebine?> PridobiAsync(int id);

        Task<int> SteviloOdprtihAsync();

        Task<RezultatPrijave> ResiAsync(int id, ResitevPodatki podatki, string administratorId);
    }

    public class PrijaveService : IPrijaveService
    {
        public const string NeobstojeceMnenje = "Prijavljeno mnenje ne obstaja.";
        public const string NeobstojecaPrijava = "Prijava ne obstaja.";
        public const string SvojaVsebina = "Svojega mnenja ali samega sebe ne morete prijaviti.";
        public const string ZePrijavljeno = "To ste že prijavili. Prijava je v obravnavi pri administratorju.";
        public const string ZeObravnavana = "Prijava je že obravnavana.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;
        private readonly IUpravljanjeUporabnikovService _uporabniki;

        public PrijaveService(ApplicationDbContext db, TimeProvider cas, IUpravljanjeUporabnikovService uporabniki)
        {
            _db = db;
            _cas = cas;
            _uporabniki = uporabniki;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<RezultatPrijave> OddajAsync(string prijaviteljId, PrijavaPodatki podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var ocena = await _db.Ocene.Include(o => o.SportniProstor).FirstOrDefaultAsync(o => o.Id == podatki.OcenaId);
            if (ocena is null)
            {
                return new RezultatPrijave(IzidPrijave.NiNajdena, NeobstojeceMnenje);
            }

            if (ocena.UporabnikId == prijaviteljId)
            {
                return new RezultatPrijave(IzidPrijave.Neveljavno, SvojaVsebina);
            }

            var vrsta = podatki.Vrsta!.Value;
            var odprte = _db.Prijave.Where(p => p.PrijaviteljId == prijaviteljId && p.Vrsta == vrsta && p.Status == StatusPrijave.Odprta);
            odprte = vrsta == VrstaPrijave.Ocena
                ? odprte.Where(p => p.OcenaId == ocena.Id)
                : odprte.Where(p => p.PrijavljenUporabnikId == ocena.UporabnikId);
            if (await odprte.AnyAsync())
            {
                return new RezultatPrijave(IzidPrijave.Podvojena, ZePrijavljeno);
            }

            var avtor = await _db.Users.Where(u => u.Id == ocena.UporabnikId).Select(u => new { u.Ime, u.Priimek }).FirstOrDefaultAsync();
            var prijava = new PrijavaVsebine
            {
                PrijaviteljId = prijaviteljId,
                Vrsta = vrsta,
                OcenaId = ocena.Id,
                PrijavljenUporabnikId = ocena.UporabnikId,
                Prijavljen = avtor is null ? "Neznan uporabnik" : $"{avtor.Ime} {avtor.Priimek}".Trim(),
                Vsebina = $"Ocena {ocena.Vrednost}/5" + (ocena.Mnenje is null ? " brez mnenja" : $": {ocena.Mnenje}"),
                Prostor = ocena.SportniProstor!.Naziv,
                Razlog = podatki.Razlog!.Value,
                Opis = string.IsNullOrWhiteSpace(podatki.Opis) ? null : podatki.Opis.Trim(),
                Oddano = Zdaj
            };
            _db.Prijave.Add(prijava);
            await _db.SaveChangesAsync();

            var sporocilo = vrsta == VrstaPrijave.Ocena
                ? "Hvala! Mnenje ste prijavili administratorju, ki ga bo pregledal."
                : $"Hvala! Uporabnika {OceneService.Avtor(avtor?.Ime, avtor?.Priimek)} ste prijavili administratorju, ki bo prijavo pregledal.";
            return new RezultatPrijave(IzidPrijave.Uspeh, sporocilo, prijava);
        }

        public async Task<IReadOnlyList<PrijavaVsebine>> MojeAsync(string prijaviteljId) =>
            await _db.Prijave.AsNoTracking()
                .Where(p => p.PrijaviteljId == prijaviteljId)
                .OrderByDescending(p => p.Oddano).ThenByDescending(p => p.Id)
                .ToListAsync();

        public async Task<IReadOnlyList<PrijavaVrstica>> SeznamAsync(StatusPrijave? status)
        {
            var prijave = await (
                from p in _db.Prijave.AsNoTracking()
                where status == null || p.Status == status
                join u in _db.Users on p.PrijaviteljId equals u.Id into prijavitelji
                from u in prijavitelji.DefaultIfEmpty()
                orderby p.Status == StatusPrijave.Odprta descending, p.Oddano descending, p.Id descending
                select new { p, u.Ime, u.Priimek })
                .ToListAsync();

            return prijave.Select(x => new PrijavaVrstica(x.p, $"{x.Ime} {x.Priimek}".Trim())).ToList();
        }

        public Task<PrijavaVsebine?> PridobiAsync(int id) =>
            _db.Prijave.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);

        public Task<int> SteviloOdprtihAsync() =>
            _db.Prijave.CountAsync(p => p.Status == StatusPrijave.Odprta);

        public async Task<RezultatPrijave> ResiAsync(int id, ResitevPodatki podatki, string administratorId)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var prijava = await _db.Prijave.FirstOrDefaultAsync(p => p.Id == id);
            if (prijava is null)
            {
                return new RezultatPrijave(IzidPrijave.NiNajdena, NeobstojecaPrijava);
            }

            if (prijava.Status != StatusPrijave.Odprta)
            {
                return new RezultatPrijave(IzidPrijave.ZeObravnavana, ZeObravnavana, prijava);
            }

            var opomba = string.IsNullOrWhiteSpace(podatki.Opomba) ? null : podatki.Opomba.Trim();
            if (podatki.Odlocitev == OdlocitevPrijave.Zavrni)
            {
                Zakljuci(prijava, StatusPrijave.Zavrnjena, opomba ?? "Administrator ni ugotovil kršitve.", administratorId);
                await _db.SaveChangesAsync();
                return new RezultatPrijave(IzidPrijave.Uspeh, "Prijava je zavrnjena.", prijava);
            }

            string ukrep;
            List<PrijavaVsebine> enake;
            if (prijava.Vrsta == VrstaPrijave.Ocena)
            {
                ukrep = "Mnenje je odstranjeno.";
                var ocena = await _db.Ocene.FirstOrDefaultAsync(o => o.Id == prijava.OcenaId);
                if (ocena is null)
                {
                    // Avtor je mnenje že izbrisal.
                    enake = [prijava];
                }
                else
                {
                    enake = await _db.Prijave.Where(p => p.Status == StatusPrijave.Odprta && p.Vrsta == VrstaPrijave.Ocena && p.OcenaId == ocena.Id).ToListAsync();
                    _db.Ocene.Remove(ocena);
                }
            }
            else
            {
                var rezultat = await _uporabniki.NastaviAktivnostAsync(prijava.PrijavljenUporabnikId, false, administratorId);
                if (rezultat.Izid != IzidUpravljanja.Uspeh)
                {
                    return new RezultatPrijave(IzidPrijave.Neveljavno, rezultat.Sporocilo, prijava);
                }

                ukrep = "Uporabnik je deaktiviran.";
                enake = await _db.Prijave.Where(p => p.Status == StatusPrijave.Odprta && p.Vrsta == VrstaPrijave.Uporabnik && p.PrijavljenUporabnikId == prijava.PrijavljenUporabnikId).ToListAsync();
            }

            // Ukrep reši tudi druge odprte prijave iste vsebine oziroma uporabnika.
            foreach (var p in enake)
            {
                Zakljuci(p, StatusPrijave.Resena, opomba ?? ukrep, administratorId);
            }

            await _db.SaveChangesAsync();
            var dodatno = enake.Count > 1 ? $" Rešene so tudi druge prijave iste vsebine ({enake.Count - 1})." : string.Empty;
            return new RezultatPrijave(IzidPrijave.Uspeh, $"Prijava je rešena. {ukrep}{dodatno}", prijava);
        }

        private void Zakljuci(PrijavaVsebine prijava, StatusPrijave status, string odlocitev, string administratorId)
        {
            prijava.Status = status;
            prijava.Odlocitev = odlocitev;
            prijava.ObravnavalId = administratorId;
            prijava.Obravnavano = Zdaj;
        }
    }
}
