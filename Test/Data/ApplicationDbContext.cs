using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Test.Models;

namespace Test.Data
{
    // Podatkovni kontekst; IdentityDbContext doda tabele uporabnikov in vlog.
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<SportniProstor> SportniProstori => Set<SportniProstor>();

        public DbSet<Rezervacija> Rezervacije => Set<Rezervacija>();

        public DbSet<Obvestilo> Obvestila => Set<Obvestilo>();

        public DbSet<SlikaProstora> SlikeProstorov => Set<SlikaProstora>();

        public DbSet<BlokadaTermina> BlokadeTerminov => Set<BlokadaTermina>();

        public DbSet<EPostnoSporocilo> EPostnaSporocila => Set<EPostnoSporocilo>();

        public DbSet<PriljubljenProstor> PriljubljeniProstori => Set<PriljubljenProstor>();

        public DbSet<Placilo> Placila => Set<Placilo>();

        public DbSet<Vracilo> Vracila => Set<Vracilo>();

        public DbSet<Ocena> Ocene => Set<Ocena>();

        public DbSet<PrijavaVsebine> Prijave => Set<PrijavaVsebine>();

        public DbSet<CakalnaLista> CakalneListe => Set<CakalnaLista>();

        public DbSet<Pogovor> Pogovori => Set<Pogovor>();

        public DbSet<SporociloPogovora> SporocilaPogovorov => Set<SporociloPogovora>();

        public DbSet<Dogodek> Dogodki => Set<Dogodek>();

        public DbSet<PrijavaNaDogodek> PrijaveNaDogodke => Set<PrijavaNaDogodek>();

        public DbSet<ZapisDnevnika> Dnevnik => Set<ZapisDnevnika>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<SportniProstor>(entity =>
            {
                // SQLite ne podpira decimal, zato je cena REAL.
                entity.Property(p => p.CenaNaUro).HasConversion<double>();
                entity.HasIndex(p => p.Mesto);

                // Urnik in cenik se vedno naložita skupaj s prostorom (US-22).
                entity.OwnsMany(p => p.DelovniDnevi, d =>
                {
                    d.ToTable("DelovniDnevi");
                    d.WithOwner().HasForeignKey("SportniProstorId");
                    d.HasKey(x => x.Id);
                });
                entity.OwnsMany(p => p.Ceniki, c =>
                {
                    c.ToTable("Ceniki");
                    c.WithOwner().HasForeignKey("SportniProstorId");
                    c.HasKey(x => x.Id);
                    c.Property(x => x.CenaNaUro).HasConversion<double>();
                });
            });

            builder.Entity<Rezervacija>(entity =>
            {
                entity.HasOne(r => r.SportniProstor)
                    .WithMany(p => p.Rezervacije)
                    .HasForeignKey(r => r.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(r => new { r.SportniProstorId, r.Zacetek });
                entity.Property(r => r.Cena).HasConversion<double>();
            });

            builder.Entity<Obvestilo>(entity =>
            {
                // Obvestilo ostane tudi po izbrisu rezervacije (US-16).
                entity.HasOne(o => o.Rezervacija)
                    .WithMany()
                    .HasForeignKey(o => o.RezervacijaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(o => new { o.UporabnikId, o.Prebrano });
            });

            builder.Entity<SlikaProstora>(entity =>
            {
                // Fotografije izbrišemo skupaj s prostorom (US-08).
                entity.HasOne(s => s.SportniProstor)
                    .WithMany()
                    .HasForeignKey(s => s.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<BlokadaTermina>(entity =>
            {
                // Blokade izbrišemo skupaj s prostorom (US-26).
                entity.HasOne(b => b.SportniProstor)
                    .WithMany()
                    .HasForeignKey(b => b.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(b => new { b.SportniProstorId, b.Zacetek });
            });

            builder.Entity<EPostnoSporocilo>(entity =>
            {
                // Poslano sporočilo ostane kot dokazilo tudi po izbrisu rezervacije (US-33).
                entity.HasOne(e => e.Rezervacija)
                    .WithMany()
                    .HasForeignKey(e => e.RezervacijaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(e => e.UporabnikId);
            });

            builder.Entity<PriljubljenProstor>(entity =>
            {
                // Vsak prostor je pri uporabniku lahko priljubljen le enkrat (US-09).
                entity.HasKey(p => new { p.UporabnikId, p.SportniProstorId });
                entity.HasOne(p => p.SportniProstor)
                    .WithMany()
                    .HasForeignKey(p => p.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Placilo>(entity =>
            {
                // Plačilo ostane v evidenci tudi po izbrisu rezervacije (US-29).
                entity.HasOne(p => p.Rezervacija)
                    .WithMany()
                    .HasForeignKey(p => p.RezervacijaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.Property(p => p.Znesek).HasConversion<double>();
                entity.HasIndex(p => p.RezervacijaId);
            });

            builder.Entity<Vracilo>(entity =>
            {
                // Vračila so del evidence plačila (US-31).
                entity.HasOne(v => v.Placilo)
                    .WithMany()
                    .HasForeignKey(v => v.PlaciloId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.Property(v => v.Znesek).HasConversion<double>();
            });

            builder.Entity<Ocena>(entity =>
            {
                // Vsak uporabnik ima za prostor eno oceno; ocene se izbrišejo s prostorom (US-34).
                entity.HasOne(o => o.SportniProstor)
                    .WithMany()
                    .HasForeignKey(o => o.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(o => new { o.SportniProstorId, o.UporabnikId }).IsUnique();
            });

            builder.Entity<PrijavaVsebine>(entity =>
            {
                // Prijava ostane kot zapis tudi po odstranitvi mnenja (US-38).
                entity.HasOne(p => p.Ocena)
                    .WithMany()
                    .HasForeignKey(p => p.OcenaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(p => p.Status);
            });

            builder.Entity<CakalnaLista>(entity =>
            {
                // Čakalna lista termina se izbriše s prostorom (US-17).
                entity.HasOne(c => c.SportniProstor)
                    .WithMany()
                    .HasForeignKey(c => c.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(c => new { c.SportniProstorId, c.Zacetek });
            });

            builder.Entity<Pogovor>(entity =>
            {
                // Uporabnik ima o posameznem prostoru en pogovor; pogovori se izbrišejo s prostorom (US-35).
                entity.HasOne(p => p.SportniProstor)
                    .WithMany()
                    .HasForeignKey(p => p.SportniProstorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(p => p.Sporocila)
                    .WithOne(s => s.Pogovor)
                    .HasForeignKey(s => s.PogovorId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(p => new { p.SportniProstorId, p.UporabnikId }).IsUnique();
                entity.HasIndex(p => p.UpravljalecId);
            });

            builder.Entity<SporociloPogovora>(entity => entity.HasIndex(s => new { s.PogovorId, s.Poslano }));

            builder.Entity<Dogodek>(entity =>
            {
                // Prijave se izbrišejo skupaj z dogodkom; uporabnik je na dogodek prijavljen največ enkrat (US-37).
                entity.HasMany(d => d.Prijave)
                    .WithOne(p => p.Dogodek)
                    .HasForeignKey(p => p.DogodekId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(d => d.Zacetek);
            });

            builder.Entity<PrijavaNaDogodek>(entity => entity.HasIndex(p => new { p.DogodekId, p.UporabnikId }).IsUnique());

            builder.Entity<ZapisDnevnika>(entity => entity.HasIndex(z => z.Cas));
        }
    }
}
