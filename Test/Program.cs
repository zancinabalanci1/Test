using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.Services;

var builder = WebApplication.CreateBuilder(args);

// Podatkovna baza (SQLite – ena datoteka, deluje lokalno, v Dockerju in na Azure brez dodatnih stroškov).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=rezervacije.db";
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));

// Uporabniki in vloge (ASP.NET Core Identity) – US-01, US-02, US-03.
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(IdentitetaNastavitve.Nastavi)
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<SlovenskeNapakeIdentity>();

// Lastne strani za prijavo in registracijo (namesto angleških strani paketa Identity.UI).
builder.Services.ConfigureApplicationCookie(moznosti =>
{
    moznosti.LoginPath = "/Racun/Prijava";
    moznosti.LogoutPath = "/Racun/Odjava";
    moznosti.AccessDeniedPath = "/Racun/DostopZavrnjen";
});

// Varnostni žig preverimo ob vsaki zahtevi: deaktiviran uporabnik je takoj odjavljen,
// sprememba vloge pa velja takoj (US-03, US-42).
builder.Services.Configure<SecurityStampValidatorOptions>(moznosti => moznosti.ValidationInterval = TimeSpan.Zero);

builder.Services.AddControllersWithViews();

// Lastne storitve
builder.Services.AddScoped<IProstorService, ProstorService>();
builder.Services.AddScoped<IRezervacijaService, RezervacijaService>();
builder.Services.AddScoped<IUporabnikiService, UporabnikiService>();
builder.Services.AddScoped<IPrijavaService, PrijavaService>();
builder.Services.AddScoped<IUpravljanjeUporabnikovService, UpravljanjeUporabnikovService>();

// Ura po slovenskem času (strežnik teče v UTC, termini so po lokalnem času).
builder.Services.AddSingleton<TimeProvider>(new SlovenskiCas());

var app = builder.Build();

// Ustvari bazo (če še ne obstaja) in jo napolni z začetnimi podatki.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.EnsureCreated();
    ZacetniPodatki.Napolni(db);

    // Vloge in demo računi z rezervacijami (na Azure se baza ob vsakem deployu ustvari na novo).
    await DemoPodatki.NapolniAsync(
        db,
        scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
        scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(),
        scope.ServiceProvider.GetRequiredService<TimeProvider>());
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Health check (uporablja ga Azure)
app.MapGet("/health", () => Results.Ok("Healthy"));

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

/// <summary>
/// Vstopna točka aplikacije. Izključena iz pokritosti kode, ker gre za konfiguracijo, ne za logiko.
/// </summary>
[ExcludeFromCodeCoverage]
public partial class Program
{
}
