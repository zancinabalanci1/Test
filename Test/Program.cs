using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Test.Data;
using Test.Models;
using Test.Services;

var builder = WebApplication.CreateBuilder(args);

// SQLite baza (ena datoteka, deluje lokalno, v Dockerju in na Azure).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=rezervacije.db";
// Urnik in cenik se naložita z eno poizvedbo skupaj s prostorom (US-22).
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)));

// Uporabniki in vloge (ASP.NET Core Identity) – US-01, US-02, US-03.
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(IdentitetaNastavitve.Nastavi)
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<SlovenskeNapakeIdentity>();

// Lastne slovenske strani za prijavo in registracijo.
builder.Services.ConfigureApplicationCookie(moznosti =>
{
    moznosti.LoginPath = "/Racun/Prijava";
    moznosti.LogoutPath = "/Racun/Odjava";
    moznosti.AccessDeniedPath = "/Racun/DostopZavrnjen";

    // API (/api/...) vrne 401/403 namesto preusmeritve na prijavo.
    moznosti.Events.OnRedirectToLogin = kontekst => PreusmeriAliVrniStatus(kontekst.HttpContext, kontekst.RedirectUri, StatusCodes.Status401Unauthorized);
    moznosti.Events.OnRedirectToAccessDenied = kontekst => PreusmeriAliVrniStatus(kontekst.HttpContext, kontekst.RedirectUri, StatusCodes.Status403Forbidden);
});

// Žig preverimo ob vsaki zahtevi, da spremembe veljajo takoj (US-03, US-42).
builder.Services.Configure<SecurityStampValidatorOptions>(moznosti => moznosti.ValidationInterval = TimeSpan.Zero);

// Enumi v JSON kot besedilo (npr. "Telovadnica").
builder.Services.AddControllersWithViews()
    .AddJsonOptions(moznosti => moznosti.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Lastne storitve
builder.Services.AddScoped<IProstorService, ProstorService>();
builder.Services.AddScoped<IRezervacijaService, RezervacijaService>();
builder.Services.AddScoped<IUporabnikiService, UporabnikiService>();
builder.Services.AddScoped<IPrijavaService, PrijavaService>();
builder.Services.AddScoped<IUpravljanjeUporabnikovService, UpravljanjeUporabnikovService>();
builder.Services.AddScoped<IUpravljanjeProstorovService, UpravljanjeProstorovService>();
builder.Services.AddScoped<IUpravljanjeRezervacijService, UpravljanjeRezervacijService>();
builder.Services.AddScoped<IObvestilaService, ObvestilaService>();
builder.Services.AddScoped<ISlikeProstorovService, SlikeProstorovService>();
builder.Services.AddScoped<IBlokadeTerminovService, BlokadeTerminovService>();
builder.Services.AddScoped<IEPostaService, EPostaService>();
builder.Services.AddScoped<IPriljubljeniService, PriljubljeniService>();
builder.Services.AddScoped<IPlacilaService, PlacilaService>();
builder.Services.AddScoped<IVracilaService, VracilaService>();
builder.Services.AddScoped<IUrnikService, UrnikService>();
builder.Services.AddScoped<IPravilaService, PravilaService>();
builder.Services.AddScoped<IVerifikacijaService, VerifikacijaService>();
builder.Services.AddScoped<IPrijaveService, PrijaveService>();
builder.Services.AddScoped<IRocniVnosService, RocniVnosService>();
builder.Services.AddScoped<IPonavljajoceService, PonavljajoceService>();
builder.Services.AddScoped<ICakalnaListaService, CakalnaListaService>();
builder.Services.AddScoped<IIzvozService, IzvozService>();
builder.Services.AddScoped<INadzornaPloscaService, NadzornaPloscaService>();
builder.Services.AddScoped<IStatistikaService, StatistikaService>();
builder.Services.AddScoped<IPogovoriService, PogovoriService>();
builder.Services.AddScoped<IDogodkiService, DogodkiService>();
builder.Services.AddScoped<IIzplacilaService, IzplacilaService>();
builder.Services.AddScoped<IDnevnikService, DnevnikService>();
builder.Services.AddScoped<IOceneService, OceneService>();

// Ura po slovenskem času (strežnik teče v UTC, termini so po lokalnem času).
builder.Services.AddSingleton<TimeProvider>(new SlovenskiCas());

var app = builder.Build();

// Ustvari bazo (če še ne obstaja) in jo napolni z začetnimi podatki.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.EnsureCreated();
    ZacetniPodatki.Napolni(db);

    // Demo podatki (na Azure se baza ob deployu ustvari na novo).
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

// Revizijska sled vseh sprememb (US-41).
app.UseMiddleware<RevizijskaSledMiddleware>();

// Health check (uporablja ga Azure)
app.MapGet("/health", () => Results.Ok("Healthy"));

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static Task PreusmeriAliVrniStatus(HttpContext http, string naslov, int status)
{
    if (http.Request.Path.StartsWithSegments("/api"))
    {
        http.Response.StatusCode = status;
    }
    else
    {
        http.Response.Redirect(naslov);
    }

    return Task.CompletedTask;
}

// Vstopna točka; izključena iz pokritosti (samo konfiguracija).
[ExcludeFromCodeCoverage]
public partial class Program
{
}
