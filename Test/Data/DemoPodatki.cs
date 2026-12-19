using Microsoft.AspNetCore.Identity;
using Test.Models;
using Test.Services;

namespace Test.Data
{
    // Demo vloge, računi in rezervacije ob vsakem zagonu (gesla so javna).
    public static class DemoPodatki
    {
        public const string GesloDemo = "Demo1234";

        // Računi, ki so izpisani na strani za prijavo – po en za vsako vlogo.
        public static readonly (string Email, string Ime, string Priimek, string Vloga)[] Racuni =
        [
            ("uporabnik@demo.si", "Ana", "Novak", Vloge.Uporabnik),
            ("upravljalec@demo.si", "Marko", "Kranjc", Vloge.Upravljalec),
            ("admin@demo.si", "Admin", "Sistema", Vloge.Administrator)
        ];

        // Dodatni uporabniki za seznam administratorja (US-39, US-42).
        public static readonly (string Email, string Ime, string Priimek, bool Aktiven)[] DodatniUporabniki =
        [
            ("luka.horvat@demo.si", "Luka", "Horvat", true),
            ("maja.zupan@demo.si", "Maja", "Zupan", true),
            ("peter.kos@demo.si", "Peter", "Kos", false)
        ];

        public static async Task NapolniAsync(
            ApplicationDbContext db,
            UserManager<ApplicationUser> uporabniki,
            RoleManager<IdentityRole> vloge,
            TimeProvider cas)
        {
            foreach (var vloga in Vloge.Vse)
            {
                if (!await vloge.RoleExistsAsync(vloga))
                {
                    await vloge.CreateAsync(new IdentityRole(vloga));
                }
            }

            foreach (var (email, ime, priimek, vloga) in Racuni)
            {
                await DodajUporabnikaAsync(uporabniki, email, ime, priimek, vloga, aktiven: true);
            }

            foreach (var (email, ime, priimek, aktiven) in DodatniUporabniki)
            {
                await DodajUporabnikaAsync(uporabniki, email, ime, priimek, Vloge.Uporabnik, aktiven);
            }

            await DodeliUpravljalcaAsync(db, uporabniki);
            await DodajDemoRezervacijeAsync(db, uporabniki, cas);
            DodajDemoBlokado(db, cas);
        }

        // Prvi prostor je čez 3 dni ob odprtju 2 uri zaprt, da je blokada vidna v koledarju (US-26).
        private static void DodajDemoBlokado(ApplicationDbContext db, TimeProvider cas)
        {
            var prostor = db.SportniProstori.OrderBy(p => p.Id).FirstOrDefault();
            if (prostor is null || db.BlokadeTerminov.Any())
            {
                return;
            }

            var zacetek = DateOnly.FromDateTime(cas.GetLocalNow().DateTime).AddDays(3).ToDateTime(prostor.DelovniCasOd);
            db.BlokadeTerminov.Add(new BlokadaTermina
            {
                SportniProstorId = prostor.Id,
                Zacetek = zacetek,
                Konec = zacetek.AddHours(2),
                Razlog = "Vzdrževanje parketa",
                UstvarilId = prostor.UpravljalecId!,
                Ustvarjeno = cas.GetUtcNow().UtcDateTime
            });
            db.SaveChanges();
        }

        // Prostori brez upravljalca dobijo demo upravljalca (US-21).
        private static async Task DodeliUpravljalcaAsync(ApplicationDbContext db, UserManager<ApplicationUser> uporabniki)
        {
            var upravljalec = await uporabniki.FindByEmailAsync(Racuni[1].Email);
            foreach (var prostor in db.SportniProstori.Where(p => p.UpravljalecId == null))
            {
                prostor.UpravljalecId = upravljalec!.Id;
            }

            await db.SaveChangesAsync();
        }

        private static async Task DodajUporabnikaAsync(
            UserManager<ApplicationUser> uporabniki, string email, string ime, string priimek, string vloga, bool aktiven)
        {
            if (await uporabniki.FindByEmailAsync(email) is not null)
            {
                return;
            }

            var uporabnik = new ApplicationUser
            {
                UserName = email,
                Email = email,
                Ime = ime,
                Priimek = priimek,
                Aktiven = aktiven,
                // Demo računi imajo potrjen e-poštni naslov (US-05).
                EmailConfirmed = true
            };
            await uporabniki.CreateAsync(uporabnik, GesloDemo);
            await uporabniki.AddToRoleAsync(uporabnik, vloga);
        }

        private static async Task DodajDemoRezervacijeAsync(
            ApplicationDbContext db, UserManager<ApplicationUser> uporabniki, TimeProvider cas)
        {
            if (db.Rezervacije.Any() || !db.SportniProstori.Any())
            {
                return;
            }

            var ana = await uporabniki.FindByEmailAsync(Racuni[0].Email);
            var prostori = db.SportniProstori.OrderBy(p => p.Id).Take(2).ToList();
            var danes = DateOnly.FromDateTime(cas.GetLocalNow().DateTime);

            Rezervacija Rezervacija(SportniProstor prostor, int cezDni, int ure, StatusRezervacije status)
            {
                // Začetek je ob odprtju prostora, da je termin vedno znotraj delovnega časa.
                var zacetek = danes.AddDays(cezDni).ToDateTime(prostor.DelovniCasOd);
                return new Rezervacija
                {
                    SportniProstorId = prostor.Id,
                    UporabnikId = ana!.Id,
                    Zacetek = zacetek,
                    Konec = zacetek.AddHours(ure),
                    Status = status,
                    Cena = Cenik.Izracunaj(prostor, zacetek, ure).Skupaj
                };
            }

            db.Rezervacije.AddRange(
                Rezervacija(prostori[0], 2, 2, StatusRezervacije.Potrjena),
                Rezervacija(prostori[^1], 5, 1, StatusRezervacije.NeObdelana),
                Rezervacija(prostori[0], -3, 1, StatusRezervacije.Potrjena),
                Rezervacija(prostori[^1], 1, 1, StatusRezervacije.Preklicana),
                // Potrjena rezervacija za jutri – ob prijavi Ana dobi opomnik (US-16).
                Rezervacija(prostori[0], 1, 1, StatusRezervacije.Potrjena));
            await db.SaveChangesAsync();
        }
    }
}
