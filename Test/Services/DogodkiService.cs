using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidDogodka
    {
        Uspeh,
        NiNajden,
        Prepovedano,
        Neveljavno,
        Konflikt
    }

    public record RezultatDogodka(
        IzidDogodka Izid, string? Sporocilo = null, DogodekDto? Dogodek = null, IReadOnlyList<UdelezenecDto>? Udelezenci = null);

    // Javni športni dogodki: objava, prijava udeležencev in seznam prijavljenih (US-37).
    public interface IDogodkiService
    {
        // Objavljeni prihajajoči dogodki, najbližji najprej.
        Task<IReadOnlyList<DogodekDto>> JavniAsync(string uporabnikId);

        // Dogodki, ki jih organizira uporabnik (tudi osnutki in pretekli).
        Task<IReadOnlyList<DogodekDto>> MojiAsync(string organizatorId);

        Task<RezultatDogodka> PodrobnostiAsync(int id, Izvajalec kdo);

        Task<RezultatDogodka> UstvariAsync(string organizatorId, DogodekPodatki podatki);

        Task<RezultatDogodka> ObjaviAsync(int id, Izvajalec kdo);

        Task<RezultatDogodka> PrijaviAsync(int id, string uporabnikId);

        Task<RezultatDogodka> OdjaviAsync(int id, string uporabnikId);

        Task<RezultatDogodka> UdelezenciAsync(int id, Izvajalec kdo);
    }

    public class DogodkiService : IDogodkiService
    {
        public const string NeobstojecDogodek = "Dogodek ne obstaja.";
        public const string TujDogodek = "Dogodek ureja drug organizator.";
        public const string VPreteklosti = "Začetek dogodka mora biti v prihodnosti.";
        public const string ZeMinil = "Dogodek je že minil.";
        public const string ZeObjavljen = "Dogodek je že objavljen.";
        public const string SvojDogodek = "Na svoj dogodek se ne morete prijaviti.";
        public const string ZePrijavljen = "Na dogodek ste že prijavljeni.";
        public const string Zaseden = "Dogodek je zaseden, prostih mest ni več.";
        public const string NiPrijave = "Na dogodek niste prijavljeni.";
        public const string NeznanUporabnik = "Neznan uporabnik";

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public DogodkiService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        private DateTime Zdaj => _cas.GetLocalNow().DateTime;

        public async Task<IReadOnlyList<DogodekDto>> JavniAsync(string uporabnikId)
        {
            var zdaj = Zdaj;
            return await DtojiAsync(
                _db.Dogodki.Where(d => d.Objavljen != null && d.Zacetek > zdaj).OrderBy(d => d.Zacetek).ThenBy(d => d.Id), uporabnikId);
        }

        public Task<IReadOnlyList<DogodekDto>> MojiAsync(string organizatorId) =>
            DtojiAsync(_db.Dogodki.Where(d => d.OrganizatorId == organizatorId).OrderBy(d => d.Zacetek).ThenBy(d => d.Id), organizatorId);

        public async Task<RezultatDogodka> PodrobnostiAsync(int id, Izvajalec kdo)
        {
            var dogodek = await NaloziAsync(id);
            if (dogodek is null || !Vidi(dogodek, kdo))
            {
                return new RezultatDogodka(IzidDogodka.NiNajden, NeobstojecDogodek);
            }

            var udelezenci = Ureja(dogodek, kdo) ? await SeznamUdelezencevAsync(dogodek) : null;
            return new RezultatDogodka(IzidDogodka.Uspeh, Dogodek: await DtoAsync(dogodek, kdo.Id), Udelezenci: udelezenci);
        }

        public async Task<RezultatDogodka> UstvariAsync(string organizatorId, DogodekPodatki podatki)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            var zdaj = Zdaj;
            if (podatki.Zacetek!.Value <= zdaj)
            {
                return new RezultatDogodka(IzidDogodka.Neveljavno, VPreteklosti);
            }

            var dogodek = new Dogodek
            {
                Naziv = podatki.Naziv!.Trim(),
                Opis = podatki.Opis!.Trim(),
                Lokacija = podatki.Lokacija!.Trim(),
                Zacetek = podatki.Zacetek.Value,
                NajvecUdelezencev = podatki.NajvecUdelezencev,
                OrganizatorId = organizatorId,
                Ustvarjen = zdaj,
                Objavljen = podatki.Objavi ? zdaj : null
            };
            _db.Dogodki.Add(dogodek);
            await _db.SaveChangesAsync();
            return new RezultatDogodka(IzidDogodka.Uspeh, Dogodek: await DtoAsync(dogodek, organizatorId));
        }

        public async Task<RezultatDogodka> ObjaviAsync(int id, Izvajalec kdo)
        {
            var dogodek = await NaloziAsync(id);
            if (dogodek is null || !Vidi(dogodek, kdo))
            {
                return new RezultatDogodka(IzidDogodka.NiNajden, NeobstojecDogodek);
            }

            if (!Ureja(dogodek, kdo))
            {
                return new RezultatDogodka(IzidDogodka.Prepovedano, TujDogodek);
            }

            if (dogodek.Objavljen is not null)
            {
                return new RezultatDogodka(IzidDogodka.Konflikt, ZeObjavljen);
            }

            if (dogodek.Zacetek <= Zdaj)
            {
                return new RezultatDogodka(IzidDogodka.Neveljavno, ZeMinil);
            }

            dogodek.Objavljen = Zdaj;
            await _db.SaveChangesAsync();
            return new RezultatDogodka(IzidDogodka.Uspeh, Dogodek: await DtoAsync(dogodek, kdo.Id));
        }

        public async Task<RezultatDogodka> PrijaviAsync(int id, string uporabnikId)
        {
            var dogodek = await NaloziAsync(id);
            if (dogodek?.Objavljen is null)
            {
                return new RezultatDogodka(IzidDogodka.NiNajden, NeobstojecDogodek);
            }

            if (dogodek.OrganizatorId == uporabnikId)
            {
                return new RezultatDogodka(IzidDogodka.Neveljavno, SvojDogodek);
            }

            var zdaj = Zdaj;
            if (dogodek.Zacetek <= zdaj)
            {
                return new RezultatDogodka(IzidDogodka.Neveljavno, ZeMinil);
            }

            if (dogodek.Prijave.Any(p => p.UporabnikId == uporabnikId))
            {
                return new RezultatDogodka(IzidDogodka.Konflikt, ZePrijavljen);
            }

            if (dogodek.Prijave.Count >= dogodek.NajvecUdelezencev)
            {
                return new RezultatDogodka(IzidDogodka.Konflikt, Zaseden);
            }

            dogodek.Prijave.Add(new PrijavaNaDogodek { UporabnikId = uporabnikId, Prijavljeno = zdaj });
            await _db.SaveChangesAsync();
            return new RezultatDogodka(IzidDogodka.Uspeh, Dogodek: await DtoAsync(dogodek, uporabnikId));
        }

        public async Task<RezultatDogodka> OdjaviAsync(int id, string uporabnikId)
        {
            var dogodek = await NaloziAsync(id);
            if (dogodek?.Objavljen is null)
            {
                return new RezultatDogodka(IzidDogodka.NiNajden, NeobstojecDogodek);
            }

            var prijava = dogodek.Prijave.FirstOrDefault(p => p.UporabnikId == uporabnikId);
            if (prijava is null)
            {
                return new RezultatDogodka(IzidDogodka.NiNajden, NiPrijave);
            }

            if (dogodek.Zacetek <= Zdaj)
            {
                return new RezultatDogodka(IzidDogodka.Neveljavno, ZeMinil);
            }

            _db.PrijaveNaDogodke.Remove(prijava);
            dogodek.Prijave.Remove(prijava);
            await _db.SaveChangesAsync();
            return new RezultatDogodka(IzidDogodka.Uspeh, Dogodek: await DtoAsync(dogodek, uporabnikId));
        }

        public async Task<RezultatDogodka> UdelezenciAsync(int id, Izvajalec kdo)
        {
            var dogodek = await NaloziAsync(id);
            if (dogodek is null || !Vidi(dogodek, kdo))
            {
                return new RezultatDogodka(IzidDogodka.NiNajden, NeobstojecDogodek);
            }

            if (!Ureja(dogodek, kdo))
            {
                return new RezultatDogodka(IzidDogodka.Prepovedano, TujDogodek);
            }

            return new RezultatDogodka(IzidDogodka.Uspeh, Udelezenci: await SeznamUdelezencevAsync(dogodek));
        }

        // Osnutek vidita samo organizator in administrator.
        private static bool Vidi(Dogodek dogodek, Izvajalec kdo) => dogodek.Objavljen is not null || Ureja(dogodek, kdo);

        private static bool Ureja(Dogodek dogodek, Izvajalec kdo) => kdo.JeAdministrator || dogodek.OrganizatorId == kdo.Id;

        private Task<Dogodek?> NaloziAsync(int id) => _db.Dogodki.Include(d => d.Prijave).FirstOrDefaultAsync(d => d.Id == id);

        private async Task<IReadOnlyList<DogodekDto>> DtojiAsync(IQueryable<Dogodek> poizvedba, string uporabnikId)
        {
            var dogodki = await poizvedba.AsNoTracking().Include(d => d.Prijave).ToListAsync();
            var uporabniki = await UporabnikiAsync(dogodki.Select(d => d.OrganizatorId));
            return dogodki.Select(d => Dto(d, uporabnikId, uporabniki)).ToList();
        }

        private async Task<DogodekDto> DtoAsync(Dogodek dogodek, string uporabnikId) =>
            Dto(dogodek, uporabnikId, await UporabnikiAsync([dogodek.OrganizatorId]));

        private static DogodekDto Dto(Dogodek d, string uporabnikId, IReadOnlyDictionary<string, ApplicationUser> uporabniki) => new(
            d.Id,
            d.Naziv,
            d.Opis,
            d.Lokacija,
            d.Zacetek,
            d.NajvecUdelezencev,
            d.Prijave.Count,
            d.NajvecUdelezencev - d.Prijave.Count,
            d.Objavljen is not null,
            Ime(uporabniki, d.OrganizatorId),
            d.OrganizatorId == uporabnikId,
            d.Prijave.Any(p => p.UporabnikId == uporabnikId));

        private async Task<IReadOnlyList<UdelezenecDto>> SeznamUdelezencevAsync(Dogodek dogodek)
        {
            var uporabniki = await UporabnikiAsync(dogodek.Prijave.Select(p => p.UporabnikId));
            return dogodek.Prijave
                .OrderBy(p => p.Prijavljeno).ThenBy(p => p.Id)
                .Select(p => new UdelezenecDto(Ime(uporabniki, p.UporabnikId), uporabniki.GetValueOrDefault(p.UporabnikId)?.Email, p.Prijavljeno))
                .ToList();
        }

        private static string Ime(IReadOnlyDictionary<string, ApplicationUser> uporabniki, string id) =>
            uporabniki.GetValueOrDefault(id)?.PolnoIme ?? NeznanUporabnik;

        private async Task<IReadOnlyDictionary<string, ApplicationUser>> UporabnikiAsync(IEnumerable<string> idji)
        {
            var seznam = idji.Distinct().ToList();
            return await _db.Users.AsNoTracking().Where(u => seznam.Contains(u.Id)).ToDictionaryAsync(u => u.Id);
        }
    }
}
