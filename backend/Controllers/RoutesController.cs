using System.Text;
using BikeRoutes.Api.Data;
using BikeRoutes.Api.Models;
using BikeRoutes.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BikeRoutes.Api.Controllers;

[ApiController]
[Route("api/routes")]
public sealed class RoutesController : ControllerBase
{
    private readonly RouteGenerator _generator;
    private readonly RouteRepository _repo;
    private readonly GpxExporter _gpx;

    public RoutesController(RouteGenerator generator, RouteRepository repo, GpxExporter gpx)
    {
        _generator = generator;
        _repo = repo;
        _gpx = gpx;
    }

    /// <summary>Generuje 1–5 wariantów trasy dla zadanych parametrów (bez zapisu).</summary>
    [HttpPost("generate")]
    public async Task<ActionResult<List<RouteCandidate>>> Generate([FromBody] GenerateRequest req, CancellationToken ct)
    {
        try
        {
            return Ok(await _generator.GenerateAsync(req, ct));
        }
        catch (GraphHopperException ex)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet]
    public ActionResult<List<SavedRoute>> GetAll() => Ok(_repo.GetAll());

    [HttpGet("{id:int}")]
    public ActionResult<SavedRoute> Get(int id)
    {
        var route = _repo.Get(id);
        return route is null ? NotFound() : Ok(route);
    }

    [HttpPost]
    public ActionResult Save([FromBody] SaveRouteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { error = "Nazwa trasy jest wymagana." });
        if (req.Route.Coordinates.Length == 0)
            return BadRequest(new { error = "Trasa nie zawiera żadnych punktów." });

        var id = _repo.Insert(req);
        return CreatedAtAction(nameof(Get), new { id }, new { id });
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id) => _repo.Delete(id) ? NoContent() : NotFound();

    /// <summary>Eksport zapisanej trasy do pliku GPX.</summary>
    [HttpGet("{id:int}/gpx")]
    public IActionResult Gpx(int id)
    {
        var route = _repo.Get(id);
        if (route is null) return NotFound();

        var gpx = _gpx.ToGpx(route);
        var fileName = $"{Sanitize(route.Name)}.gpx";
        return File(Encoding.UTF8.GetBytes(gpx), "application/gpx+xml", fileName);
    }

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(clean) ? "trasa" : clean;
    }
}
