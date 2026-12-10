using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Services;

var builder = WebApplication.CreateBuilder(args);

// Podatkovna baza (SQLite – ena datoteka, deluje lokalno, v Dockerju in na Azure brez dodatnih stroškov).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=rezervacije.db";
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));

// Uporabniki: registracija, prijava in odjava (ASP.NET Core Identity).
builder.Services
    .AddDefaultIdentity<IdentityUser>(options =>
    {
        // Verifikacija računa po e-pošti pride v US-05, zato je zaenkrat izklopljena.
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// Lastne storitve
builder.Services.AddScoped<IProstorService, ProstorService>();
builder.Services.AddScoped<IRezervacijaService, RezervacijaService>();

// Ura po slovenskem času (strežnik teče v UTC, termini so po lokalnem času).
builder.Services.AddSingleton<TimeProvider>(new SlovenskiCas());

var app = builder.Build();

// Ustvari bazo (če še ne obstaja) in jo napolni z začetnimi podatki.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.EnsureCreated();
    ZacetniPodatki.Napolni(db);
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

// Strani za registracijo in prijavo (/Identity/Account/Register, /Identity/Account/Login)
app.MapRazorPages();

app.Run();

/// <summary>
/// Vstopna točka aplikacije. Izključena iz pokritosti kode, ker gre za konfiguracijo, ne za logiko.
/// </summary>
[ExcludeFromCodeCoverage]
public partial class Program
{
}
