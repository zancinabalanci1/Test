using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;

namespace Test.Services
{
    public enum IzidVracila
    {
        Uspeh,
        NiNajdeno,
        Prepovedano,
        NiUpraviceno,
        ZeVrnjeno,
        Neuspesno
    }

    public record RezultatVracila(IzidVracila Izid, string Sporocilo, Vracilo? Vracilo = null);

    // Opravljeno plačilo, kot ga vidi upravljalec, z izračunom vračila (US-31).
    public record PlaciloZaUpravljalca(
        int PlaciloId,
        int? RezervacijaId,
        string Prostor,
        string Uporabnik,
        DateTime? Zacetek,
        StatusRezervacije? StatusRezervacije,
        decimal Znesek,
        StatusPlacila Status,
        string Kartica,
        string Referenca,
        DateTime Placano,
        decimal? ZnesekVracila,
        string Pravilo,
        bool LahkoVrne,
        Vracilo? ZadnjeVracilo);

    // Pravila vračila (US-31).
    public static class PravilaVracila
    {
        public static readonly TimeSpan PravocasniPreklic = TimeSpan.FromHours(24);
        public const int NajstarejsePlaciloDni = 180;

        // Znesek in opis pravila ali null z razlogom, zakaj vračilo ni mogoče.
        public static (decimal? Znesek, string Pravilo) Izracunaj(Placilo placilo, Rezervacija? rezervacija)
        {
            if (rezervacija is null)
            {
                return (null, "Rezervacija plačila ne obstaja več, zato vračila ni mogoče preveriti.");
            }

            return rezervacija.Status switch
            {
                StatusRezervacije.Zavrnjena => (placilo.Znesek, "100 % – rezervacijo je zavrnil upravljalec."),
                StatusRezervacije.Preklicana when rezervacija.Preklicano is not DateTime preklic
                    || rezervacija.Zacetek - preklic >= PravocasniPreklic =>
                    (placilo.Znesek, "100 % – preklic vsaj 24 ur pred začetkom."),
                StatusRezervacije.Preklicana => (Math.Round(placilo.Znesek / 2, 2), "50 % – preklic manj kot 24 ur pred začetkom."),
                _ => (null, "Vračilo je mogoče le za preklicano ali zavrnjeno rezervacijo.")
            };
        }
    }

    // Pregled plačil in vračila denarja za upravljalca (US-31).
    public interface IVracilaService
    {
        // Opravljena plačila za prostore izvajalca (administrator vidi vsa), najnovejša najprej.
        Task<IReadOnlyList<PlaciloZaUpravljalca>> PlacilaAsync(Izvajalec kdo);

        Task<RezultatVracila> VrniAsync(int placiloId, Izvajalec kdo);
    }

    public class VracilaService : IVracilaService
    {
        public const string NeobstojecePlacilo = "Plačilo ne obstaja.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public VracilaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<PlaciloZaUpravljalca>> PlacilaAsync(Izvajalec kdo)
        {
            var placila = await _db.Placila
                .AsNoTracking()
                .Include(p => p.Rezervacija!.SportniProstor)
                .Where(p => p.Status != StatusPlacila.Zavrnjeno && p.Rezervacija != null)
                .Where(p => kdo.JeAdministrator || p.Rezervacija!.SportniProstor!.UpravljalecId == kdo.Id)
                .OrderByDescending(p => p.Ustvarjeno)
                .ThenByDescending(p => p.Id)
                .ToListAsync();

            var idji = placila.Select(p => p.Id).ToList();
            var vracila = (await _db.Vracila.AsNoTracking().Where(v => idji.Contains(v.PlaciloId)).ToListAsync())
                .GroupBy(v => v.PlaciloId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.Id).First());
            var uporabniki = await UporabnikiAsync(placila.Select(p => p.UporabnikId).Distinct().ToList());

            return placila.Select(p =>
            {
                var r = p.Rezervacija!;
                var (znesek, pravilo) = p.Status == StatusPlacila.Vrnjeno
                    ? (null, "Denar je že vrnjen.")
                    : PravilaVracila.Izracunaj(p, r);
                return new PlaciloZaUpravljalca(
                    p.Id, r.Id, r.SportniProstor!.Naziv, uporabniki.GetValueOrDefault(p.UporabnikId, p.UporabnikId),
                    r.Zacetek, r.Status, p.Znesek, p.Status, p.Kartica, p.Referenca, p.Ustvarjeno,
                    znesek, pravilo, znesek is not null, vracila.GetValueOrDefault(p.Id));
            }).ToList();
        }

        public async Task<RezultatVracila> VrniAsync(int placiloId, Izvajalec kdo)
        {
            var placilo = await _db.Placila
                .Include(p => p.Rezervacija!.SportniProstor)
                .FirstOrDefaultAsync(p => p.Id == placiloId && p.Status != StatusPlacila.Zavrnjeno);
            if (placilo is null)
            {
                return new RezultatVracila(IzidVracila.NiNajdeno, NeobstojecePlacilo);
            }

            var rezervacija = placilo.Rezervacija;
            if (!kdo.JeAdministrator && (rezervacija is null || rezervacija.SportniProstor!.UpravljalecId != kdo.Id))
            {
                return new RezultatVracila(IzidVracila.Prepovedano, "Plačilo je za prostor, ki ga upravlja drug upravljalec.");
            }

            if (placilo.Status == StatusPlacila.Vrnjeno)
            {
                return new RezultatVracila(IzidVracila.ZeVrnjeno, $"Denar za plačilo {placilo.Referenca} je že vrnjen.");
            }

            var (znesek, pravilo) = PravilaVracila.Izracunaj(placilo, rezervacija);
            if (znesek is null)
            {
                return new RezultatVracila(IzidVracila.NiUpraviceno, pravilo);
            }

            var zdaj = Zdaj;
            var vracilo = new Vracilo
            {
                Placilo = placilo,
                Znesek = znesek.Value,
                Pravilo = pravilo,
                IzvedelId = kdo.Id,
                Ustvarjeno = zdaj
            };
            _db.Vracila.Add(vracilo);

            // Simuliran prehod: prestarega plačila ni več mogoče dobropisati na kartico.
            if (zdaj - placilo.Ustvarjeno > TimeSpan.FromDays(PravilaVracila.NajstarejsePlaciloDni))
            {
                vracilo.Status = StatusVracila.Neuspesno;
                vracilo.Napaka = $"Plačilo je starejše od {PravilaVracila.NajstarejsePlaciloDni} dni, zato ga ni mogoče vrniti na kartico.";
                await _db.SaveChangesAsync();
                return new RezultatVracila(IzidVracila.Neuspesno, $"Vračilo ni uspelo: {vracilo.Napaka}", vracilo);
            }

            vracilo.Status = StatusVracila.Izvedeno;
            placilo.Status = StatusPlacila.Vrnjeno;
            await EPostaBesedila.DodajObvestiloVracilaAsync(_db, rezervacija!, placilo, vracilo, zdaj);
            await _db.SaveChangesAsync();

            return new RezultatVracila(IzidVracila.Uspeh,
                $"Vračilo {EPostaBesedila.Znesek(vracilo.Znesek)} za plačilo {placilo.Referenca} je izvedeno ({pravilo}) " +
                "Uporabnik je obveščen po e-pošti.", vracilo);
        }

        private async Task<Dictionary<string, string>> UporabnikiAsync(List<string> idji)
        {
            var uporabniki = await _db.Users
                .AsNoTracking()
                .Where(u => idji.Contains(u.Id) && u.Email != null)
                .Select(u => new { u.Id, u.Email })
                .ToListAsync();
            return uporabniki.ToDictionary(u => u.Id, u => u.Email!);
        }
    }
}
