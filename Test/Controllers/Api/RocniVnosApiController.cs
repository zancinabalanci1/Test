using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Models;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za ročni vnos rezervacije (US-25).
    [ApiController]
    [Route("api/rezervacije/rocni-vnos")]
    [Produces("application/json")]
    [Authorize(Roles = Vloge.Upravljalec + "," + Vloge.Administrator)]
    public class RocniVnosApiController : ControllerBase
    {
        private readonly IRocniVnosService _vnos;

        public RocniVnosApiController(IRocniVnosService vnos)
        {
            _vnos = vnos;
        }

        // POST: /api/rezervacije/rocni-vnos  { "prostorId": 3, "zacetek": "2027-01-10T10:00:00", "trajanjeUr": 2, "stranka": "ŠD Brezno", "kontakt": "041 123 456" }
        // 201 vnesena, 404 prostor, 403 tuj prostor, 400 neveljaven termin ali brez stranke, 409 zaseden termin
        [HttpPost]
        public async Task<ActionResult<RocnaRezervacijaDto>> Vnesi([FromBody] RocniVnosPodatki podatki)
        {
            var rezultat = await _vnos.VnesiAsync(podatki, Izvajalec.Iz(User));
            if (rezultat.Izid == IzidRocnegaVnosa.Uspeh)
            {
                var r = rezultat.Rezervacija!;
                return Created($"/api/rezervacije/{r.Id}", new RocnaRezervacijaDto(
                    r.Id, r.SportniProstorId, r.SportniProstor!.Naziv, r.Zacetek, r.Konec, r.Status, r.Cena,
                    rezultat.Stranka!, r.StrankaKontakt, r.UporabnikId != RocniVnosService.ZunanjaStranka, r.Opomba));
            }

            var status = rezultat.Izid switch
            {
                IzidRocnegaVnosa.NiNajden => StatusCodes.Status404NotFound,
                IzidRocnegaVnosa.Prepovedano => StatusCodes.Status403Forbidden,
                IzidRocnegaVnosa.Zaseden => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }
    }
}
