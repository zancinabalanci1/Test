using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za izvoz rezervacij v Excel (US-27).
    [ApiController]
    [Route("api/rezervacije/izvoz")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class IzvozApiController : ControllerBase
    {
        public const string GlavaSteviloVrstic = "X-Stevilo-Vrstic";

        private readonly IIzvozService _izvoz;

        public IzvozApiController(IIzvozService izvoz)
        {
            _izvoz = izvoz;
        }

        // GET: /api/rezervacije/izvoz?prostorId=2&od=2027-01-01&do=2027-01-31&status=Potrjena&kontakti=true
        // 200 datoteka .xlsx, 400 neveljavno obdobje, 403 tuj prostor, 404 neobstoječ prostor
        [HttpGet]
        [Produces(XlsxZapis.TipVsebine, "application/problem+json")]
        public async Task<IActionResult> Izvozi([FromQuery] IzvozPodatki podatki)
        {
            var rezultat = await _izvoz.IzvoziAsync(podatki, Izvajalec.Iz(User));
            if (rezultat.Izid == IzidIzvoza.Uspeh)
            {
                Response.Headers[GlavaSteviloVrstic] = rezultat.SteviloVrstic.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return File(rezultat.Datoteka!, XlsxZapis.TipVsebine, rezultat.ImeDatoteke);
            }

            var status = rezultat.Izid == IzidIzvoza.NiNajden ? StatusCodes.Status404NotFound : StatusCodes.Status403Forbidden;
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
