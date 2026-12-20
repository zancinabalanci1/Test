using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidSerije
    {
        Uspeh,
        NiNajden,
        Neveljavno,
        NiProstih
    }

    public record RezultatSerije(IzidSerije Izid, string Sporocilo, PredogledSerije? Predogled = null, IReadOnlyList<Rezervacija>? Rezervacije = null, string? Serija = null);

    // Ponavljajoče se (sezonske) rezervacije (US-13).
    public interface IPonavljajoceService
    {
        Task<SportniProstor?> ProstorAsync(int prostorId);

        // Preveri razpoložljivost vseh terminov serije.
        Task<RezultatSerije> PreveriAsync(SerijaPodatki podatki);

        // Rezervira proste termine serije; zasedene preskoči.
        Task<RezultatSerije> UstvariAsync(SerijaPodatki podatki, string uporabnikId);
    }

    public class PonavljajoceService : IPonavljajoceService
    {
        public const string BrezTerminov = "V izbranem obdobju ni nobenega izbranega dne v tednu.";
        public const string NiProstih = "Noben termin serije ni prost. Izberite drugo uro, dan ali obdobje.";
        public static readonly string PrevecTerminov = $"Ponavljajoča rezervacija ima lahko največ {SerijaPodatki.NajvecTerminov} terminov. Skrajšajte obdobje.";

        private static readonly CultureInfo Sl = CultureInfo.InvariantCulture;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public PonavljajoceService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public Task<SportniProstor?> ProstorAsync(int prostorId) =>
            _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);

        public async Task<RezultatSerije> PreveriAsync(SerijaPodatki podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var prostor = await _db.SportniProstori.FirstOrDefaultAsync(p => p.Id == podatki.ProstorId && p.Aktiven);
            if (prostor is null)
            {
                return new RezultatSerije(IzidSerije.NiNajden, RezervacijaService.NeobstojecProstor);
            }

            var zacetki = podatki.Zacetki();
            if (zacetki.Count == 0)
            {
                return new RezultatSerije(IzidSerije.Neveljavno, BrezTerminov);
            }

            if (zacetki.Count > SerijaPodatki.NajvecTerminov)
            {
                return new RezultatSerije(IzidSerije.Neveljavno, PrevecTerminov);
            }

            // Zasedenost in blokade za celotno obdobje naložimo enkrat.
            var od = zacetki[0];
            var doo = zacetki[^1].AddHours(podatki.TrajanjeUr);
            var zasedeno = await _db.Rezervacije
                .Where(r => r.SportniProstorId == prostor.Id && RezervacijaService.AktivniStatusi.Contains(r.Status) && r.Zacetek < doo && r.Konec > od)
                .Select(r => new { r.Zacetek, r.Konec })
                .ToListAsync();
            var blokade = await BlokadeTerminovService.PrekrivajoceAsync(_db, [prostor.Id], od, doo);

            var termini = zacetki.Select(zacetek =>
            {
                var konec = zacetek.AddHours(podatki.TrajanjeUr);
                var razlog = RezervacijaService.PreveriTermin(prostor, zacetek, podatki.TrajanjeUr, Zdaj)
                    ?? (zasedeno.Any(z => z.Zacetek < konec && z.Konec > zacetek) ? "Termin je že zaseden." : null)
                    ?? blokade.Where(b => b.Zacetek < konec && b.Konec > zacetek).Select(b => $"Termin je zaprt ({b.Razlog}).").FirstOrDefault();
                return new TerminSerije(zacetek, konec, razlog is null, razlog, Cenik.Izracunaj(prostor, zacetek, podatki.TrajanjeUr).Skupaj);
            }).ToList();

            var predogled = new PredogledSerije(prostor.Id, prostor.Naziv, termini);
            var sporocilo = predogled.Zasedenih == 0
                ? $"Vseh {termini.Count} terminov je prostih."
                : $"Prostih je {predogled.Prostih} od {termini.Count} terminov. Zasedeni termini bodo izpuščeni.";
            return new RezultatSerije(IzidSerije.Uspeh, sporocilo, predogled);
        }

        public async Task<RezultatSerije> UstvariAsync(SerijaPodatki podatki, string uporabnikId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uporabnikId);

            var preverjanje = await PreveriAsync(podatki);
            if (preverjanje.Izid != IzidSerije.Uspeh)
            {
                return preverjanje;
            }

            var predogled = preverjanje.Predogled!;
            if (predogled.Prostih == 0)
            {
                return new RezultatSerije(IzidSerije.NiProstih, NiProstih, predogled);
            }

            var prostor = await _db.SportniProstori.FirstAsync(p => p.Id == predogled.ProstorId);
            var serija = Guid.NewGuid().ToString();
            var rezervacije = predogled.Termini.Where(t => t.Prost).Select(t => new Rezervacija
            {
                SportniProstorId = prostor.Id,
                SportniProstor = prostor,
                UporabnikId = uporabnikId,
                Zacetek = t.Zacetek,
                Konec = t.Konec,
                Status = StatusRezervacije.NeObdelana,
                Cena = t.Cena,
                Ustvarjeno = _cas.GetUtcNow().UtcDateTime,
                Serija = serija
            }).ToList();
            _db.Rezervacije.AddRange(rezervacije);
            await _db.SaveChangesAsync();

            // Eno zbirno potrdilo za celo serijo namesto sporočila za vsak termin (US-33).
            var uporabnik = await _db.Users.Where(u => u.Id == uporabnikId).Select(u => new { u.Email, u.Ime }).FirstOrDefaultAsync();
            if (!string.IsNullOrEmpty(uporabnik?.Email))
            {
                _db.EPostnaSporocila.Add(new EPostnoSporocilo
                {
                    UporabnikId = uporabnikId,
                    Prejemnik = uporabnik.Email,
                    Zadeva = $"Prejeli smo vašo ponavljajočo rezervacijo – {prostor.Naziv}",
                    Besedilo = Potrdilo(uporabnik.Ime, prostor, predogled, rezervacije),
                    Poslano = Zdaj,
                    Rezervacija = rezervacije[0]
                });
                await _db.SaveChangesAsync();
            }

            var preskoceno = predogled.Zasedenih == 0 ? string.Empty : $" Izpuščenih zasedenih terminov: {predogled.Zasedenih}.";
            return new RezultatSerije(IzidSerije.Uspeh,
                $"Oddali ste ponavljajočo rezervacijo {rezervacije.Count} terminov za »{prostor.Naziv}« ({EPostaBesedila.Znesek(predogled.SkupnaCena)}). " +
                $"Upravljalec bo termine pregledal.{preskoceno}",
                predogled, rezervacije, serija);
        }

        public static string Potrdilo(string ime, SportniProstor prostor, PredogledSerije predogled, IReadOnlyList<Rezervacija> rezervacije)
        {
            var besedilo = new StringBuilder()
                .AppendLine(string.IsNullOrWhiteSpace(ime) ? "Pozdravljeni," : $"Pozdravljeni, {ime},")
                .AppendLine()
                .AppendLine($"prejeli smo vašo ponavljajočo rezervacijo za »{prostor.Naziv}« ({prostor.Naslov}, {prostor.Mesto}). Upravljalec bo termine pregledal in o odločitvi vas bomo obvestili.")
                .AppendLine()
                .AppendLine($"Rezervirani termini ({rezervacije.Count}):");
            foreach (var r in rezervacije)
            {
                besedilo.AppendLine($"– #{r.Id}: {Opis(r.Zacetek, r.Konec)}, {EPostaBesedila.Znesek(r.Cena)}");
            }

            foreach (var t in predogled.Termini.Where(t => !t.Prost))
            {
                besedilo.AppendLine($"– izpuščeno {Opis(t.Zacetek, t.Konec)}: {t.Razlog}");
            }

            return besedilo
                .AppendLine()
                .AppendLine($"Skupna cena: {EPostaBesedila.Znesek(predogled.SkupnaCena)}")
                .AppendLine()
                .Append("Lep pozdrav,\nekipa ŠportRezerviraj")
                .ToString()
                .ReplaceLineEndings("\n");
        }

        private static string Opis(DateTime zacetek, DateTime konec) =>
            $"{zacetek.ToString("d. M. yyyy", Sl)} {zacetek.ToString("HH:mm", Sl)}–{konec.ToString("HH:mm", Sl)}";
    }
}
