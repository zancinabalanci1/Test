using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidPlacila
    {
        Uspeh,
        NiNajdena,
        Neveljavno,
        ZePlacano,
        Zavrnjeno
    }

    public record RezultatPlacila(IzidPlacila Izid, string Sporocilo, Rezervacija? Rezervacija = null, Placilo? Placilo = null);

    // Spletno plačilo rezervacij (US-29).
    public interface IPlacilaService
    {
        // Preveri, ali uporabnik lahko plača rezervacijo.
        Task<RezultatPlacila> PripraviAsync(int rezervacijaId, string uporabnikId);

        // Plača rezervacijo s kartico; neuspešno plačilo se tudi evidentira.
        Task<RezultatPlacila> PlacajAsync(PlaciloZahteva zahteva, string uporabnikId);

        // Vsa plačila uporabnika, najnovejša najprej.
        Task<IReadOnlyList<Placilo>> MojaAsync(string uporabnikId);
    }

    public class PlacilaService : IPlacilaService
    {
        public const string NeobstojecaRezervacija = "Rezervacija ne obstaja.";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public PlacilaService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        // Id-ji uspešno plačanih rezervacij.
        internal static async Task<IReadOnlySet<int>> PlaceneAsync(ApplicationDbContext db, IReadOnlyCollection<int> rezervacije)
        {
            var placane = await db.Placila
                .Where(p => p.Status == StatusPlacila.Uspesno && p.RezervacijaId != null && rezervacije.Contains(p.RezervacijaId.Value))
                .Select(p => p.RezervacijaId!.Value)
                .ToListAsync();
            return placane.ToHashSet();
        }

        public async Task<RezultatPlacila> PripraviAsync(int rezervacijaId, string uporabnikId)
        {
            var rezervacija = await _db.Rezervacije
                .Include(r => r.SportniProstor)
                .FirstOrDefaultAsync(r => r.Id == rezervacijaId && r.UporabnikId == uporabnikId);

            // Tujo rezervacijo obravnavamo kot neobstoječo.
            if (rezervacija is null)
            {
                return new RezultatPlacila(IzidPlacila.NiNajdena, NeobstojecaRezervacija);
            }

            if ((await PlaceneAsync(_db, [rezervacija.Id])).Count > 0)
            {
                return new RezultatPlacila(IzidPlacila.ZePlacano, $"Rezervacija #{rezervacija.Id} je že plačana.", rezervacija);
            }

            var napaka = !RezervacijaService.AktivniStatusi.Contains(rezervacija.Status)
                ? "Plačati je mogoče samo aktivno (oddano ali potrjeno) rezervacijo."
                : rezervacija.Zacetek <= Zdaj
                    ? "Termin je že minil, zato rezervacije ni več mogoče plačati."
                    : rezervacija.Cena <= 0
                        ? "Rezervacija je brezplačna, zato plačilo ni potrebno."
                        : null;

            return napaka is null
                ? new RezultatPlacila(IzidPlacila.Uspeh, $"Za plačilo: {EPostaBesedila.Znesek(rezervacija.Cena)}.", rezervacija)
                : new RezultatPlacila(IzidPlacila.Neveljavno, napaka, rezervacija);
        }

        public async Task<RezultatPlacila> PlacajAsync(PlaciloZahteva zahteva, string uporabnikId)
        {
            ArgumentNullException.ThrowIfNull(zahteva);

            var priprava = await PripraviAsync(zahteva.RezervacijaId, uporabnikId);
            if (priprava.Izid != IzidPlacila.Uspeh)
            {
                return priprava;
            }

            var rezervacija = priprava.Rezervacija!;
            var zdaj = Zdaj;
            if (SimuliranPlacilniPrehod.JePotekla(zahteva.Veljavnost, zdaj))
            {
                return new RezultatPlacila(IzidPlacila.Neveljavno,
                    $"Kartica je potekla (veljala je do {zahteva.Veljavnost}). Preverite datum veljavnosti ali uporabite drugo kartico.", rezervacija);
            }

            var napaka = SimuliranPlacilniPrehod.Bremeni(zahteva.StevilkaKartice);
            var placilo = new Placilo
            {
                Rezervacija = rezervacija,
                UporabnikId = uporabnikId,
                Znesek = rezervacija.Cena,
                Status = napaka is null ? StatusPlacila.Uspesno : StatusPlacila.Zavrnjeno,
                Kartica = SimuliranPlacilniPrehod.Oznaka(zahteva.StevilkaKartice),
                Referenca = "PL-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(),
                Napaka = napaka,
                Ustvarjeno = zdaj
            };
            _db.Placila.Add(placilo);

            if (napaka is not null)
            {
                await _db.SaveChangesAsync();
                return new RezultatPlacila(IzidPlacila.Zavrnjeno,
                    $"Plačilo ni uspelo: {napaka} Znesek ni bil bremenjen. Poskusite z drugo kartico.", rezervacija, placilo);
            }

            // Potrdilo o plačilu po e-pošti (US-33).
            await EPostaBesedila.DodajPotrdiloPlacilaAsync(_db, rezervacija, placilo, zdaj);
            await _db.SaveChangesAsync();

            return new RezultatPlacila(IzidPlacila.Uspeh,
                $"Plačilo {EPostaBesedila.Znesek(placilo.Znesek)} za rezervacijo #{rezervacija.Id} je uspelo " +
                $"(referenca {placilo.Referenca}). Potrdilo smo poslali na vašo e-pošto.", rezervacija, placilo);
        }

        public async Task<IReadOnlyList<Placilo>> MojaAsync(string uporabnikId)
        {
            return await _db.Placila
                .AsNoTracking()
                .Where(p => p.UporabnikId == uporabnikId)
                .OrderByDescending(p => p.Ustvarjeno)
                .ThenByDescending(p => p.Id)
                .ToListAsync();
        }
    }
}
