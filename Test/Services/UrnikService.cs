using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidUrnika
    {
        Uspeh,
        NiNajden,
        Prepovedano,
        Neveljavno,
        Konflikt
    }

    public record RezultatUrnika(IzidUrnika Izid, string Sporocilo, SportniProstor? Prostor = null, CenovnoObdobje? Cena = null);

    // Delovni čas in cenik prostora (US-22).
    public interface IUrnikService
    {
        // Urnik in cenik aktivnega prostora za vse obiskovalce.
        Task<SportniProstor?> JavniAsync(int prostorId);

        // Prostor za urejanje urnika (samo upravljalec ali administrator).
        Task<RezultatUrnika> PridobiAsync(int prostorId, Izvajalec kdo);

        Task<RezultatUrnika> ShraniUrnikAsync(int prostorId, UrnikPodatki podatki, Izvajalec kdo);

        Task<RezultatUrnika> DodajCenoAsync(int prostorId, CenovnoObdobjePodatki podatki, Izvajalec kdo);

        Task<RezultatUrnika> PosodobiCenoAsync(int prostorId, int cenaId, CenovnoObdobjePodatki podatki, Izvajalec kdo);

        Task<RezultatUrnika> OdstraniCenoAsync(int prostorId, int cenaId, Izvajalec kdo);
    }

    public class UrnikService : IUrnikService
    {
        public const string NeobstojecaCena = "Postavka cenika ne obstaja.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public UrnikService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public Task<SportniProstor?> JavniAsync(int prostorId) =>
            _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId && p.Aktiven);

        public async Task<RezultatUrnika> PridobiAsync(int prostorId, Izvajalec kdo)
        {
            var prostor = await _db.SportniProstori.FirstOrDefaultAsync(p => p.Id == prostorId);
            if (prostor is null)
            {
                return new RezultatUrnika(IzidUrnika.NiNajden, RezultatProstora.Neobstojec.Sporocilo!);
            }

            return !kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id
                ? new RezultatUrnika(IzidUrnika.Prepovedano, RezultatProstora.Tuj.Sporocilo!)
                : new RezultatUrnika(IzidUrnika.Uspeh, string.Empty, prostor);
        }

        public async Task<RezultatUrnika> ShraniUrnikAsync(int prostorId, UrnikPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var rezultat = await PridobiAsync(prostorId, kdo);
            if (rezultat.Izid != IzidUrnika.Uspeh)
            {
                return rezultat;
            }

            var prostor = rezultat.Prostor!;
            if (podatki.Dnevi.GroupBy(d => d.Dan).Any(g => g.Count() > 1))
            {
                return new RezultatUrnika(IzidUrnika.Neveljavno, "Vsak dan v tednu je lahko v urniku le enkrat.");
            }

            // Shranimo le dneve, ki se razlikujejo od privzetega delovnega časa.
            var novi = podatki.Dnevi
                .Where(d => d.Zaprto || d.Od!.Value != prostor.DelovniCasOd || d.Do!.Value != prostor.DelovniCasDo)
                .Select(d => new DelovniDan { Dan = d.Dan!.Value, Zaprto = d.Zaprto, Od = d.Od ?? default, Do = d.Do ?? default })
                .ToList();

            // Prihajajoče rezervacije morajo ostati v delovnem času.
            var preizkus = new SportniProstor { DelovniCasOd = prostor.DelovniCasOd, DelovniCasDo = prostor.DelovniCasDo, DelovniDnevi = novi };
            var zdaj = _cas.GetLocalNow().DateTime;
            var rezervacije = await _db.Rezervacije
                .AsNoTracking()
                .Where(r => r.SportniProstorId == prostorId && r.Zacetek >= zdaj && RezervacijaService.AktivniStatusi.Contains(r.Status))
                .OrderBy(r => r.Zacetek)
                .ToListAsync();
            var izven = rezervacije.Where(r => !JeVDelovnemCasu(preizkus, r)).ToList();
            if (izven.Count > 0)
            {
                var prva = izven[0];
                return new RezultatUrnika(IzidUrnika.Konflikt,
                    $"Novemu urniku ne ustreza {izven.Count} prihajajočih rezervacij (npr. #{prva.Id}, " +
                    $"{prva.Zacetek.ToString("d. M. yyyy HH:mm", CultureInfo.InvariantCulture)}). Najprej jih zavrnite ali prilagodite urnik.");
            }

            prostor.DelovniDnevi.Clear();
            prostor.DelovniDnevi.AddRange(novi);
            await _db.SaveChangesAsync();
            return new RezultatUrnika(IzidUrnika.Uspeh, $"Urnik prostora »{prostor.Naziv}« je shranjen.", prostor);
        }

        public async Task<RezultatUrnika> DodajCenoAsync(int prostorId, CenovnoObdobjePodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var rezultat = await PridobiAsync(prostorId, kdo);
            if (rezultat.Izid != IzidUrnika.Uspeh)
            {
                return rezultat;
            }

            var prostor = rezultat.Prostor!;
            var cena = new CenovnoObdobje();
            var konflikt = Prekrivanje(prostor, podatki, null);
            if (konflikt is not null)
            {
                return konflikt;
            }

            Prenesi(podatki, cena);
            prostor.Ceniki.Add(cena);
            await _db.SaveChangesAsync();
            return new RezultatUrnika(IzidUrnika.Uspeh, $"Cena {Opis(cena)} je dodana v cenik.", prostor, cena);
        }

        public async Task<RezultatUrnika> PosodobiCenoAsync(int prostorId, int cenaId, CenovnoObdobjePodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var rezultat = await PridobiAsync(prostorId, kdo);
            if (rezultat.Izid != IzidUrnika.Uspeh)
            {
                return rezultat;
            }

            var prostor = rezultat.Prostor!;
            var cena = prostor.Ceniki.FirstOrDefault(c => c.Id == cenaId);
            if (cena is null)
            {
                return new RezultatUrnika(IzidUrnika.NiNajden, NeobstojecaCena);
            }

            var konflikt = Prekrivanje(prostor, podatki, cena);
            if (konflikt is not null)
            {
                return konflikt;
            }

            Prenesi(podatki, cena);
            await _db.SaveChangesAsync();
            return new RezultatUrnika(IzidUrnika.Uspeh, $"Cena {Opis(cena)} je posodobljena.", prostor, cena);
        }

        public async Task<RezultatUrnika> OdstraniCenoAsync(int prostorId, int cenaId, Izvajalec kdo)
        {
            var rezultat = await PridobiAsync(prostorId, kdo);
            if (rezultat.Izid != IzidUrnika.Uspeh)
            {
                return rezultat;
            }

            var prostor = rezultat.Prostor!;
            var cena = prostor.Ceniki.FirstOrDefault(c => c.Id == cenaId);
            if (cena is null)
            {
                return new RezultatUrnika(IzidUrnika.NiNajden, NeobstojecaCena);
            }

            prostor.Ceniki.Remove(cena);
            await _db.SaveChangesAsync();
            return new RezultatUrnika(IzidUrnika.Uspeh, $"Cena {Opis(cena)} je odstranjena iz cenika. Velja osnovna cena.", prostor, cena);
        }

        // Npr. "sob–ned 18:00 – 23:00: 100 €/uro".
        public static string Opis(CenovnoObdobje c) =>
            $"{Urnik.Opis(c.Dnevi)} {Urnik.Cas(c.Od, c.Do)}: {EPostaBesedila.Znesek(c.CenaNaUro)}/uro";

        // Celotna rezervacija mora biti znotraj delovnega časa svojega dne.
        private static bool JeVDelovnemCasu(SportniProstor prostor, Rezervacija r)
        {
            var (odprto, od, doo) = Urnik.DelovniCas(prostor, r.Zacetek.DayOfWeek);
            return odprto && TimeOnly.FromDateTime(r.Zacetek) >= od && r.Konec <= r.Zacetek.Date.Add(doo.ToTimeSpan());
        }

        // Cene se na istem dnevu ne smejo prekrivati, da je cena vsake ure enolična.
        private static RezultatUrnika? Prekrivanje(SportniProstor prostor, CenovnoObdobjePodatki podatki, CenovnoObdobje? razen)
        {
            var obstojeca = prostor.Ceniki.FirstOrDefault(c => c != razen
                && (c.Dnevi & podatki.Dnevi!.Value) != 0
                && c.Od < podatki.Do!.Value
                && c.Do > podatki.Od!.Value);
            return obstojeca is null
                ? null
                : new RezultatUrnika(IzidUrnika.Konflikt, $"Cena se prekriva z obstoječo postavko cenika ({Opis(obstojeca)}).");
        }

        private static void Prenesi(CenovnoObdobjePodatki podatki, CenovnoObdobje cena)
        {
            cena.Dnevi = podatki.Dnevi!.Value;
            cena.Od = podatki.Od!.Value;
            cena.Do = podatki.Do!.Value;
            cena.CenaNaUro = podatki.CenaNaUro;
        }
    }
}
