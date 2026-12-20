using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.ViewModels;

namespace Test.Services
{
    public enum IzidIzvoza
    {
        Uspeh,
        NiNajden,
        Prepovedano
    }

    public record RezultatIzvoza(IzidIzvoza Izid, string Sporocilo, byte[]? Datoteka = null, string? ImeDatoteke = null, int SteviloVrstic = 0);

    // Izvoz rezervacij prostorov, ki jih izvajalec upravlja, v Excel (US-27).
    public interface IIzvozService
    {
        Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo);

        Task<RezultatIzvoza> IzvoziAsync(IzvozPodatki podatki, Izvajalec kdo);
    }

    public class IzvozService : IIzvozService
    {
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _cas;

        public IzvozService(ApplicationDbContext db, TimeProvider cas)
        {
            _db = db;
            _cas = cas;
        }

        public async Task<IReadOnlyList<SportniProstor>> ProstoriAsync(Izvajalec kdo) =>
            await _db.SportniProstori.AsNoTracking()
                .Where(p => kdo.JeAdministrator || p.UpravljalecId == kdo.Id)
                .OrderBy(p => p.Naziv)
                .ToListAsync();

        public async Task<RezultatIzvoza> IzvoziAsync(IzvozPodatki podatki, Izvajalec kdo)
        {
            ArgumentNullException.ThrowIfNull(podatki);

            if (podatki.ProstorId is int prostorId)
            {
                var prostor = await _db.SportniProstori.AsNoTracking().FirstOrDefaultAsync(p => p.Id == prostorId);
                if (prostor is null)
                {
                    return new RezultatIzvoza(IzidIzvoza.NiNajden, RezultatProstora.Neobstojec.Sporocilo!);
                }

                if (!kdo.JeAdministrator && prostor.UpravljalecId != kdo.Id)
                {
                    return new RezultatIzvoza(IzidIzvoza.Prepovedano, RezultatProstora.Tuj.Sporocilo!);
                }
            }

            // Upravljalec vidi samo rezervacije svojih prostorov (dovoljeni obseg podatkov).
            var poizvedba = _db.Rezervacije.AsNoTracking().Include(r => r.SportniProstor)
                .Where(r => kdo.JeAdministrator || r.SportniProstor!.UpravljalecId == kdo.Id);
            if (podatki.ProstorId is int id)
            {
                poizvedba = poizvedba.Where(r => r.SportniProstorId == id);
            }

            if (podatki.Od is DateOnly od)
            {
                var odCas = od.ToDateTime(TimeOnly.MinValue);
                poizvedba = poizvedba.Where(r => r.Zacetek >= odCas);
            }

            if (podatki.Do is DateOnly doo)
            {
                var doCas = doo.AddDays(1).ToDateTime(TimeOnly.MinValue);
                poizvedba = poizvedba.Where(r => r.Zacetek < doCas);
            }

            if (podatki.Status is StatusRezervacije status)
            {
                poizvedba = poizvedba.Where(r => r.Status == status);
            }

            var rezervacije = await poizvedba.OrderBy(r => r.Zacetek).ThenBy(r => r.Id).ToListAsync();
            var idji = rezervacije.Select(r => r.UporabnikId).Distinct().ToList();
            var uporabniki = await _db.Users.AsNoTracking().Where(u => idji.Contains(u.Id)).ToDictionaryAsync(u => u.Id);
            var rezervacijeIdji = rezervacije.Select(r => r.Id).ToList();
            var placane = (await _db.Placila.AsNoTracking()
                .Where(p => p.RezervacijaId != null && rezervacijeIdji.Contains(p.RezervacijaId.Value) && p.Status == StatusPlacila.Uspesno)
                .Select(p => p.RezervacijaId!.Value)
                .ToListAsync()).ToHashSet();

            var glava = new List<string> { "Št.", "Prostor", "Datum", "Začetek", "Konec", "Trajanje (h)", "Uporabnik / stranka" };
            var sirine = new List<double> { 7, 28, 12, 9, 9, 12, 28 };
            if (podatki.Kontakti)
            {
                glava.Add("E-pošta / kontakt");
                sirine.Add(28);
            }

            glava.AddRange(["Status", "Cena", "Plačano", "Vrsta", "Oddano"]);
            sirine.AddRange([18, 12, 10, 14, 17]);

            var vrstice = rezervacije.Select(r =>
            {
                var uporabnik = uporabniki.GetValueOrDefault(r.UporabnikId);
                var celice = new List<CelicaXlsx>
                {
                    new(r.Id, SlogCelice.Stevilo),
                    new(r.SportniProstor!.Naziv),
                    new(r.Zacetek.Date, SlogCelice.Datum),
                    new(r.Zacetek, SlogCelice.Ura),
                    new(r.Konec, SlogCelice.Ura),
                    new((int)(r.Konec - r.Zacetek).TotalHours, SlogCelice.Stevilo),
                    new(uporabnik?.PolnoIme ?? r.Stranka ?? "Neznan uporabnik")
                };
                if (podatki.Kontakti)
                {
                    celice.Add(new(uporabnik?.Email ?? r.StrankaKontakt));
                }

                celice.AddRange(
                [
                    new(r.Status.Opis()),
                    new(r.Cena, SlogCelice.Znesek),
                    new(placane.Contains(r.Id) ? "da" : "ne"),
                    new(r.RocniVnos ? "ročni vnos" : r.Serija is null ? "spletna" : "serija"),
                    new(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(r.Ustvarjeno, DateTimeKind.Utc), _cas.LocalTimeZone), SlogCelice.DatumInUra)
                ]);
                return (IReadOnlyList<CelicaXlsx>)celice;
            }).ToList();

            var datoteka = XlsxZapis.Ustvari("Rezervacije", glava, vrstice, sirine);
            var ime = $"rezervacije_{_cas.GetLocalNow().DateTime.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture)}.xlsx";
            return new RezultatIzvoza(IzidIzvoza.Uspeh, $"Izvoženih rezervacij: {vrstice.Count}.", datoteka, ime, vrstice.Count);
        }
    }
}
