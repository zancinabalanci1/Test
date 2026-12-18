using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za spletna plačila prijavljenega uporabnika (US-29).
    [ApiController]
    [Route("api/placila")]
    [Produces("application/json")]
    [Authorize]
    public class PlacilaApiController : ControllerBase
    {
        private readonly IPlacilaService _placila;

        public PlacilaApiController(IPlacilaService placila)
        {
            _placila = placila;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        // GET: /api/placila
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<PlaciloDto>>> Moja()
        {
            var placila = await _placila.MojaAsync(UporabnikId);
            return Ok(placila.Select(PlaciloDto.Iz).ToList());
        }

        // POST: /api/placila  { "rezervacijaId": 5, "stevilkaKartice": "4242 4242 4242 4242", "imetnik": "Ana Novak", "veljavnost": "12/28", "cvc": "123" }
        // 201 plačano, 402 kartica zavrnjena, 409 že plačano, 400 rezervacije ni mogoče plačati, 404 neobstoječa rezervacija
        [HttpPost]
        public async Task<ActionResult<PlaciloDto>> Placaj([FromBody] PlaciloZahteva zahteva)
        {
            var rezultat = await _placila.PlacajAsync(zahteva, UporabnikId);
            var status = rezultat.Izid switch
            {
                IzidPlacila.Uspeh => StatusCodes.Status201Created,
                IzidPlacila.Zavrnjeno => StatusCodes.Status402PaymentRequired,
                IzidPlacila.ZePlacano => StatusCodes.Status409Conflict,
                IzidPlacila.NiNajdena => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status400BadRequest
            };

            if (status == StatusCodes.Status201Created)
            {
                var dto = PlaciloDto.Iz(rezultat.Placilo!);
                return Created($"/api/placila/{dto.Id}", dto);
            }

            var napaka = new ProblemDetails { Status = status, Title = rezultat.Sporocilo };
            if (rezultat.Placilo is not null)
            {
                // Tudi zavrnjeno plačilo je evidentirano.
                napaka.Extensions["placiloId"] = rezultat.Placilo.Id;
            }

            return new ObjectResult(napaka) { StatusCode = status };
        }
    }
}
