using BikeRoutes.Api.Data;
using BikeRoutes.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace BikeRoutes.Api.Controllers;

/// <summary>Odczyt i edycja ustawień generowania z poziomu UI (trwale w SQLite).</summary>
[ApiController]
[Route("api/config")]
public sealed class ConfigController : ControllerBase
{
    private readonly SettingsStore _settings;

    public ConfigController(SettingsStore settings) => _settings = settings;

    [HttpGet]
    public ActionResult<GenerationOptions> Get() => Ok(_settings.Get());

    [HttpPut]
    public ActionResult<GenerationOptions> Update([FromBody] GenerationOptions incoming)
        => Ok(_settings.Update(incoming));
}
