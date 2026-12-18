using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za pregled plačil in vračila denarja (US-31).
    [ApiController]
    [Route("api/vracila")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class VracilaApiController : ControllerBase
    {
        private readonly IVracilaService _vracila;

        public VracilaApiController(IVracilaService vracila)
        {
            _vracila = vracila;
        }

        // GET: /api/vracila/placila – opravljena plačila za moje prostore z izračunom vračila
        [HttpGet("placila")]
        public async Task<ActionResult<IReadOnlyList<PlaciloZaUpravljalcaDto>>> Placila()
        {
            var placila = await _vracila.PlacilaAsync(Izvajalec.Iz(User));
            return Ok(placila.Select(PlaciloZaUpravljalcaDto.Iz).ToList());
        }

        // POST: /api/vracila  { "placiloId": 3 }
        // 201 izvedeno, 400 ni upravičeno, 409 že vrnjeno, 502 neuspešno vračilo, 403 tuj prostor, 404 neobstoječe plačilo
        [HttpPost]
        public async Task<ActionResult<VraciloDto>> Vrni([FromBody] VraciloZahteva zahteva)
        {
            var rezultat = await _vracila.VrniAsync(zahteva.PlaciloId, Izvajalec.Iz(User));
            if (rezultat.Izid == IzidVracila.Uspeh)
            {
                var dto = VraciloDto.Iz(rezultat.Vracilo!);
                return Created($"/api/vracila/{dto.Id}", dto);
            }

            var status = rezultat.Izid switch
            {
                IzidVracila.NiNajdeno => StatusCodes.Status404NotFound,
                IzidVracila.Prepovedano => StatusCodes.Status403Forbidden,
                IzidVracila.ZeVrnjeno => StatusCodes.Status409Conflict,
                IzidVracila.Neuspesno => StatusCodes.Status502BadGateway,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
