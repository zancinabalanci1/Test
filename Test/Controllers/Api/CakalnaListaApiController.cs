using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Test.Services;
using Test.ViewModels;

namespace Test.Controllers.Api
{
    // REST API za čakalno listo (US-17).
    [ApiController]
    [Route("api/cakalna-lista")]
    [Produces("application/json")]
    [Authorize]
    public class CakalnaListaApiController : ControllerBase
    {
        private readonly ICakalnaListaService _lista;

        public CakalnaListaApiController(ICakalnaListaService lista)
        {
            _lista = lista;
        }

        private string UporabnikId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // POST: /api/cakalna-lista  { "prostorId": 2, "zacetek": "2027-01-12T10:00:00", "trajanjeUr": 1 }
        // 201 prijavljen, 404 prostor, 400 neveljaven ali prost termin, 409 že na listi
        [HttpPost]
        public async Task<ActionResult<MestoNaCakalniListi>> Prijavi([FromBody] CakalnaListaPodatki podatki)
        {
            var rezultat = await _lista.PrijaviAsync(UporabnikId, podatki);
            if (rezultat.Izid == IzidCakalneListe.Uspeh)
            {
                return Created($"/api/cakalna-lista/{rezultat.Mesto!.Id}", rezultat.Mesto);
            }

            var status = rezultat.Izid switch
            {
                IzidCakalneListe.NiNajden => StatusCodes.Status404NotFound,
                IzidCakalneListe.Podvojena => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return new ObjectResult(new ProblemDetails { Status = status, Title = rezultat.Sporocilo }) { StatusCode = status };
        }

        // GET: /api/cakalna-lista/moje
        [HttpGet("moje")]
        public async Task<ActionResult<IReadOnlyList<MestoNaCakalniListi>>> Moje()
        {
            return Ok(await _lista.MojeAsync(UporabnikId));
        }

        // DELETE: /api/cakalna-lista/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Odstrani(int id)
        {
            return await _lista.OdstraniAsync(id, UporabnikId)
                ? NoContent()
                : new ObjectResult(new ProblemDetails { Status = 404, Title = "Tega vnosa na vaši čakalni listi ni." }) { StatusCode = 404 };
        }
    }
}
